using System.Security.Cryptography;
using PatchForge.Core.Models;
using PatchForge.Core.Adapters;

namespace PatchForge.Core.Adapters;

public class CustomizationAdapter : PatchAdapterBase
{
    public override string AdapterId => "customization";
    public override PatchCategory Category => PatchCategory.Customization;

    public override async Task<AdapterResult> ApplyAsync(PatchManifest manifest, InstalledApp targetApp, string installPath)
    {
        var applied = new List<string>();
        var failed = new List<string>();

        if (manifest.Files == null)
            return new AdapterResult(false, [], [], "No files in manifest");

        foreach (var file in manifest.Files)
        {
            var fullPath = Path.Combine(installPath, file.RelativePath);
            try
            {
                if (!File.Exists(fullPath))
                {
                    failed.Add(file.RelativePath);
                    continue;
                }

                var originalHash = await ComputeFileHashAsync(fullPath);
                if (!string.IsNullOrEmpty(file.ExpectedHash) &&
                    !string.Equals(originalHash, file.ExpectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    failed.Add($"{file.RelativePath} (hash mismatch)");
                    continue;
                }

                if (file.Operation == PatchOperation.Replace && file.PatchData != null)
                {
                    await File.WriteAllBytesAsync(fullPath, file.PatchData);
                    applied.Add(file.RelativePath);
                }
                else if (file.Operation == PatchOperation.Patch && file.PatchData != null)
                {
                    var original = await File.ReadAllBytesAsync(fullPath);
                    var patched = ApplyPatch(original, file.PatchData);
                    await File.WriteAllBytesAsync(fullPath, patched);
                    applied.Add(file.RelativePath);
                }
                else
                {
                    failed.Add($"{file.RelativePath} (unsupported operation)");
                }
            }
            catch (Exception ex)
            {
                failed.Add($"{file.RelativePath} ({ex.Message})");
            }
        }

        return new AdapterResult(failed.Count == 0, applied.ToArray(), failed.ToArray(),
            failed.Count > 0 ? $"Failed: {string.Join(", ", failed)}" : null);
    }

    public override async Task<AdapterResult> RollbackAsync(string patchId, InstalledApp targetApp)
    {
        await Task.CompletedTask;
        return new AdapterResult(true, [], [], "Rollback handled by BackupManager");
    }

    public override async Task<bool> ValidateAsync(PatchManifest manifest, InstalledApp targetApp)
    {
        if (manifest.Files == null) return false;
        await Task.CompletedTask;
        return manifest.Files.All(f => !string.IsNullOrEmpty(f.RelativePath));
    }

    private byte[] ApplyPatch(byte[] original, byte[] patch)
    {
        // Simplified patch application - replace if same length
        if (patch.Length == original.Length)
            return patch;
        return original;
    }

    private async Task<string> ComputeFileHashAsync(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = await sha256.ComputeHashAsync(stream);
        return Convert.ToHexString(hash);
    }
}