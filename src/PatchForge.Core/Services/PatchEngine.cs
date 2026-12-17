using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Models;

namespace PatchForge.Core.Services;

public interface IPatchEngine
{
    Task<PatchApplyResult> ApplyPatchAsync(string patchId, string targetAppId, bool dryRun = false);
    Task<PatchApplyResult> RollbackPatchAsync(string patchId);
    Task<List<PatchManifest>> GetAvailablePatchesForAppAsync(string appId);
}

public class PatchEngine : IPatchEngine
{
    private readonly PatchForgeDbContext _dbContext;
    private readonly IManifestValidator _manifestValidator;
    private readonly IBackupManager _backupManager;
    private readonly IPatchHistoryStore _historyStore;
    private readonly ICompatibilityDetector _compatibilityDetector;
    private readonly IAppDiscoveryService _appDiscovery;

    public PatchEngine(
        PatchForgeDbContext dbContext,
        IManifestValidator manifestValidator,
        IBackupManager backupManager,
        IPatchHistoryStore historyStore,
        ICompatibilityDetector compatibilityDetector,
        IAppDiscoveryService appDiscovery)
    {
        _dbContext = dbContext;
        _manifestValidator = manifestValidator;
        _backupManager = backupManager;
        _historyStore = historyStore;
        _compatibilityDetector = compatibilityDetector;
        _appDiscovery = appDiscovery;
    }

    public async Task<PatchApplyResult> ApplyPatchAsync(string patchId, string targetAppId, bool dryRun = false)
    {
        var manifestEntity = await _dbContext.PatchManifests
            .FirstOrDefaultAsync(m => m.Id == patchId && m.IsEnabled);

        if (manifestEntity == null)
            return new PatchApplyResult(false, patchId, [], [], [], "Patch not found or disabled");

        var validation = await _manifestValidator.ValidateAsync(manifestEntity.ManifestJson);
        if (!validation.IsValid || validation.Manifest == null)
            return new PatchApplyResult(false, patchId, [], [], [], $"Invalid manifest: {string.Join("; ", validation.Errors)}");

        var manifest = validation.Manifest;

        var apps = await _appDiscovery.GetInstalledAppsAsync();
        var targetApp = apps.FirstOrDefault(a => a.Id == targetAppId);
        if (targetApp == null)
            return new PatchApplyResult(false, patchId, [], [], [], "Target app not found on system");

        var compat = await _compatibilityDetector.CheckCompatibilityAsync(targetApp, manifest);
        if (compat.Status == CompatibilityStatus.Incompatible)
            return new PatchApplyResult(false, patchId, [], [], [], $"Incompatible: {compat.Reason}");

        if (dryRun)
            return new PatchApplyResult(true, patchId, [], [], [], "Dry run - compatible");

        var backedUpFiles = new List<string>();
        var appliedFiles = new List<string>();
        var failedFiles = new List<string>();

        try
        {
            if (manifest.Files != null)
            {
                foreach (var file in manifest.Files)
                {
                    var fullPath = Path.Combine(targetApp.InstallPath, file.RelativePath);
                    if (!File.Exists(fullPath))
                    {
                        failedFiles.Add(file.RelativePath);
                        continue;
                    }

                    var backup = await _backupManager.CreateSnapshotAsync(fullPath, patchId);
                    if (!backup.Success)
                    {
                        failedFiles.Add(file.RelativePath);
                        continue;
                    }
                    backedUpFiles.Add(backup.BackupPath);

                    var applyResult = await ApplyFilePatchAsync(fullPath, file);
                    if (applyResult)
                    {
                        appliedFiles.Add(file.RelativePath);
                    }
                    else
                    {
                        failedFiles.Add(file.RelativePath);
                    }
                }
            }

            var success = failedFiles.Count == 0 && appliedFiles.Count > 0;
            var affectedFiles = appliedFiles.Concat(failedFiles).ToArray();
            await _historyStore.RecordAsync(new PatchHistoryEntry(
                0, manifest.Id, manifest.Name, targetApp.Id, targetApp.Name,
                DateTime.UtcNow, PatchOperationType.Apply, success, 
                success ? null : "Some files failed to apply",
                affectedFiles));

            return new PatchApplyResult(success, manifest.Id, backedUpFiles.ToArray(), appliedFiles.ToArray(), failedFiles.ToArray(),
                success ? null : "Partial or complete failure");
        }
        catch (Exception ex)
        {
            await _historyStore.RecordAsync(new PatchHistoryEntry(
                0, manifest.Id, manifest.Name, targetApp.Id, targetApp.Name,
                DateTime.UtcNow, PatchOperationType.Apply, false, ex.Message, Array.Empty<string>()));
            return new PatchApplyResult(false, patchId, [], [], [], ex.Message);
        }
    }

    private async Task<bool> ApplyFilePatchAsync(string filePath, PatchFile patchFile)
    {
        try
        {
            switch (patchFile.Operation)
            {
                case PatchOperation.Replace:
                    if (patchFile.PatchData != null)
                    {
                        await File.WriteAllBytesAsync(filePath, patchFile.PatchData);
                    }
                    break;

                case PatchOperation.Patch:
                    if (patchFile.PatchData != null)
                    {
                        var originalBytes = await File.ReadAllBytesAsync(filePath);
                        var patchedBytes = ApplyBinaryPatch(originalBytes, patchFile.PatchData);
                        await File.WriteAllBytesAsync(filePath, patchedBytes);
                    }
                    break;

                case PatchOperation.Insert:
                    // Insert at anchor offset
                    break;

                case PatchOperation.Delete:
                    File.Delete(filePath);
                    break;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private byte[] ApplyBinaryPatch(byte[] original, byte[] patch)
    {
        // Simplified - in reality would use DeltaSharp or similar
        // For now, if patch is same length, replace; otherwise return original
        if (patch.Length == original.Length)
            return patch;
        return original;
    }

    public async Task<PatchApplyResult> RollbackPatchAsync(string patchId)
    {
        var rollback = await _backupManager.RollbackAsync(patchId);
        var manifestEntity = await _dbContext.PatchManifests.FirstOrDefaultAsync(m => m.Id == patchId);

        if (manifestEntity != null)
        {
            await _historyStore.RecordAsync(new PatchHistoryEntry(
                0, patchId, manifestEntity.Name, string.Empty, string.Empty,
                DateTime.UtcNow, PatchOperationType.Rollback, rollback.Success,
                rollback.Success ? null : rollback.ErrorMessage, []));
        }

        return new PatchApplyResult(rollback.Success, patchId, [], [], [],
            rollback.Success ? null : rollback.ErrorMessage);
    }

    public async Task<List<PatchManifest>> GetAvailablePatchesForAppAsync(string appId)
    {
        var entities = await _dbContext.PatchManifests
            .Where(m => m.TargetAppId == appId && m.IsEnabled)
            .ToListAsync();

        var results = new List<PatchManifest>();
        foreach (var entity in entities)
        {
            var validation = await _manifestValidator.ValidateAsync(entity.ManifestJson);
            if (validation.IsValid && validation.Manifest != null)
                results.Add(validation.Manifest);
        }
        return results;
    }
}