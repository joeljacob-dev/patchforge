using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PatchForge.Core.Adapters;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.Core.Packaging;

public enum InstallationStage
{
    Discovery,
    ManifestValidation,
    IntegrityVerification,
    TrustEvaluation,
    CompatibilityChecking,
    DependencyResolution,
    InstallationPreview,
    UserApproval,
    BackupCreation,
    Installation,
    PostInstallationVerification,
    HistoryRecording,
    Completed,
    Failed,
    RolledBack
}

public record InstallationStageResult(
    InstallationStage Stage,
    bool Success,
    string? ErrorMessage,
    Dictionary<string, object> Data,
    DateTime Timestamp);

public record TransactionalInstallResult(
    bool Success,
    string PackageId,
    List<InstallationStageResult> StageResults,
    string[] BackedUpFiles,
    string[] AppliedFiles,
    string[] FailedFiles,
    string? ErrorMessage,
    bool RollbackPerformed);

public interface IPackageInstaller
{
    /// <summary>
    /// Installs a package from the local repository into the target app. Packages that are not
    /// signed by a registered publisher need <paramref name="userPreApproved"/>; packages whose
    /// signature fails are never installed.
    /// </summary>
    Task<TransactionalInstallResult> InstallPackageAsync(
        string packageId,
        string targetAppId,
        bool userPreApproved = false);

    /// <summary>
    /// Restores every file the installed package changed, and deletes the files it created.
    /// </summary>
    Task<TransactionalInstallResult> RollbackInstallationAsync(string packageId);

    Task<List<InstallationStageResult>> GetInstallationHistoryAsync(string packageId);

    /// <summary>
    /// Verifies the package's signature against its publisher's registered key and reports how
    /// far it can be trusted.
    /// </summary>
    Task<PackageTrustResult> EvaluateTrustAsync(string packageId);

    Task<bool> IsInstalledAsync(string packageId);
}

public class TransactionalPackageInstaller : IPackageInstaller
{
    private readonly IPatchRepository _repository;
    private readonly IDependencyResolver _dependencyResolver;
    private readonly IManifestValidator _manifestValidator;
    private readonly ICompatibilityDetector _compatibilityDetector;
    private readonly IBackupManager _backupManager;
    private readonly IPatchHistoryStore _historyStore;
    private readonly IAppDiscoveryService _appDiscovery;
    private readonly IPackageTrustService _trustService;
    private readonly Dictionary<string, List<InstallationStageResult>> _installationRecords = new();

    private static readonly string[] ExecutableExtensions = [".exe", ".com", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".sys"];

    /// <summary>A planned change to one file. NewContent null means delete.</summary>
    private sealed record FileChange(string RelativePath, string FullPath, bool Existed, byte[]? NewContent);

    private sealed record InstallState(string TargetAppId, string TargetAppName);

    public TransactionalPackageInstaller(
        IPatchRepository repository,
        IDependencyResolver dependencyResolver,
        IManifestValidator manifestValidator,
        ICompatibilityDetector compatibilityDetector,
        IBackupManager backupManager,
        IPatchHistoryStore historyStore,
        IAppDiscoveryService appDiscovery,
        IPackageTrustService trustService)
    {
        _repository = repository;
        _dependencyResolver = dependencyResolver;
        _manifestValidator = manifestValidator;
        _compatibilityDetector = compatibilityDetector;
        _backupManager = backupManager;
        _historyStore = historyStore;
        _appDiscovery = appDiscovery;
        _trustService = trustService;
    }

    public async Task<TransactionalInstallResult> InstallPackageAsync(
        string packageId,
        string targetAppId,
        bool userPreApproved = false)
    {
        var stages = new List<InstallationStageResult>();
        var backedUpFiles = new List<string>();
        var appliedFiles = new List<string>();
        var stage = InstallationStage.Discovery;
        var changesStarted = false;
        PackageMetadata? metadata = null;
        InstalledApp? targetApp = null;

        void Passed(Dictionary<string, object>? data = null) =>
            stages.Add(new InstallationStageResult(stage, true, null, data ?? [], DateTime.UtcNow));

        try
        {
            // 1. Discovery
            metadata = await _repository.GetPackageMetadataAsync(packageId)
                ?? throw new InvalidOperationException($"Package not found: {packageId}");
            var existing = await GetInstallStateAsync(packageId);
            if (existing != null)
                throw new InvalidOperationException(
                    $"Package '{packageId}' is already installed on {existing.TargetAppName}. Roll it back before installing it again.");
            Passed(new() { ["metadata"] = metadata });

            // 2. Manifest validation
            stage = InstallationStage.ManifestValidation;
            var manifest = await _repository.GetPackageManifestAsync(packageId)
                ?? throw new InvalidOperationException($"Cannot read manifest for package: {packageId}");
            if (!string.Equals(manifest.Id, packageId, StringComparison.Ordinal))
                throw new InvalidOperationException($"Manifest ID '{manifest.Id}' does not match package ID '{packageId}'.");
            var validation = await _manifestValidator.ValidateAsync(JsonSerializer.Serialize(manifest));
            if (!validation.IsValid)
                throw new InvalidOperationException($"Manifest validation failed: {string.Join("; ", validation.Errors)}");
            if (manifest.Hooks is { Length: > 0 })
                throw new InvalidOperationException(FunctionalityAdapter.NativeBridgeUnavailableMessage);
            Passed(new() { ["manifest"] = manifest });

            // 3. Integrity: archive structure, and every payload file matches the hash in the metadata
            stage = InstallationStage.IntegrityVerification;
            var archiveCheck = await _repository.VerifyPackageAsync(packageId);
            if (!archiveCheck.IsValid)
                throw new InvalidOperationException($"Integrity verification failed: {string.Join("; ", archiveCheck.Errors)}");
            var payloadHashes = new Dictionary<string, string>(metadata.PayloadHashes ?? [], StringComparer.OrdinalIgnoreCase);
            foreach (var entry in await _repository.ListPackageFilesAsync(packageId))
            {
                if (!payloadHashes.TryGetValue(entry.Name, out var expected)
                    || !string.Equals(expected, entry.Hash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        $"Payload file '{entry.Name}' does not match the package metadata. The package may have been altered.");
            }
            Passed();

            // 4. Trust
            stage = InstallationStage.TrustEvaluation;
            var trust = await EvaluateTrustAsync(packageId, metadata);
            if (!await _trustService.CanInstallAsync(trust, userPreApproved))
            {
                throw new InvalidOperationException("Installation not allowed: " + (trust switch
                {
                    { IsSigned: true, SignatureError: { Length: > 0 } error } =>
                        $"signature check failed ({error}). The package may have been altered.",
                    { TrustLevel: PackageTrustLevel.Revoked } => $"publisher is revoked: {trust.RevocationReason}",
                    _ => $"{trust.Reason} Explicit approval required."
                }));
            }
            Passed(new() { ["trustResult"] = trust });

            // 5. Compatibility
            stage = InstallationStage.CompatibilityChecking;
            targetApp = (await _appDiscovery.GetInstalledAppsAsync()).FirstOrDefault(a => a.Id == targetAppId)
                ?? throw new InvalidOperationException($"Target app not found: {targetAppId}");
            if (string.IsNullOrWhiteSpace(targetApp.InstallPath) || !Directory.Exists(targetApp.InstallPath))
                throw new InvalidOperationException($"{targetApp.Name} has no install folder that PATCHFORGE can find.");
            var compatibility = await _compatibilityDetector.CheckCompatibilityAsync(targetApp, manifest);
            if (compatibility.Status == CompatibilityStatus.Incompatible)
                throw new InvalidOperationException($"Incompatible: {compatibility.Reason}");
            Passed(new() { ["targetApp"] = targetApp, ["compatibility"] = compatibility });

            // 6. Dependencies and conflicts with what is already installed
            stage = InstallationStage.DependencyResolution;
            var installedOnApp = await GetInstalledPackagesAsync(targetApp.Id);
            await CheckDependenciesAndConflictsAsync(packageId, manifest, targetApp, installedOnApp);
            Passed(new() { ["installedPackages"] = installedOnApp.ToArray() });

            // 7. Plan every change in memory, so nothing is touched unless all of it can be applied
            stage = InstallationStage.InstallationPreview;
            var changes = await PlanChangesAsync(packageId, manifest, targetApp, payloadHashes);
            await CheckFileOwnershipAsync(changes, installedOnApp);
            Passed(new() { ["filesToModify"] = changes.Select(c => c.RelativePath).ToArray() });

            // 8. Approval (enforced with trust in stage 4)
            stage = InstallationStage.UserApproval;
            Passed(new() { ["userApproved"] = userPreApproved, ["trustLevel"] = trust.TrustLevel.ToString() });

            // 9. Backups. Snapshots left by an earlier attempt describe files as they were then.
            stage = InstallationStage.BackupCreation;
            await _backupManager.DiscardSnapshotsAsync(packageId);
            changesStarted = true;
            foreach (var change in changes)
            {
                if (change.Existed)
                {
                    var backup = await _backupManager.CreateSnapshotAsync(change.FullPath, packageId);
                    if (!backup.Success)
                        throw new InvalidOperationException($"Backup failed for {change.RelativePath}: {backup.ErrorMessage}");
                    backedUpFiles.Add(backup.BackupPath);
                }
                else
                {
                    await _backupManager.RecordAbsentFileAsync(change.FullPath, packageId);
                }
            }
            Passed(new() { ["backedUpFiles"] = backedUpFiles.ToArray() });

            // 10. Apply
            stage = InstallationStage.Installation;
            foreach (var change in changes)
            {
                if (change.NewContent == null)
                {
                    if (File.Exists(change.FullPath))
                        File.Delete(change.FullPath);
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(change.FullPath)!);
                    var temp = change.FullPath + ".pfnew";
                    await File.WriteAllBytesAsync(temp, change.NewContent);
                    File.Move(temp, change.FullPath, overwrite: true);
                }
                appliedFiles.Add(change.RelativePath);
            }
            Passed(new() { ["appliedFiles"] = appliedFiles.ToArray() });

            // 11. Verify what is on disk now
            stage = InstallationStage.PostInstallationVerification;
            foreach (var change in changes)
            {
                var ok = change.NewContent == null
                    ? !File.Exists(change.FullPath)
                    : File.Exists(change.FullPath) && HashOf(await File.ReadAllBytesAsync(change.FullPath)) == HashOf(change.NewContent);
                if (!ok)
                    throw new InvalidOperationException($"{change.RelativePath} does not have the expected content after installation.");
            }
            Passed();

            // 12. History. Installed state is read from it, so this must succeed.
            stage = InstallationStage.HistoryRecording;
            await _historyStore.RecordAsync(new PatchHistoryEntry(
                0, packageId, metadata.Name, targetApp.Id, targetApp.Name, DateTime.UtcNow,
                PatchOperationType.Apply, true, null, appliedFiles.ToArray()));
            Passed();

            stages.Add(new InstallationStageResult(InstallationStage.Completed, true, null, [], DateTime.UtcNow));
            _installationRecords[packageId] = stages;
            return new TransactionalInstallResult(true, packageId, stages, backedUpFiles.ToArray(),
                appliedFiles.ToArray(), [], null, false);
        }
        catch (Exception ex)
        {
            stages.Add(new InstallationStageResult(stage, false, ex.Message, [], DateTime.UtcNow));
            var error = ex.Message;
            var rolledBack = false;

            if (changesStarted)
            {
                var undo = await _backupManager.RollbackAsync(packageId);
                rolledBack = undo.Success || undo.RestoredCount + undo.FailedCount == 0;
                if (rolledBack)
                {
                    await _backupManager.DiscardSnapshotsAsync(packageId);
                    stages.Add(new InstallationStageResult(InstallationStage.RolledBack, true, null, [], DateTime.UtcNow));
                }
                else
                {
                    // Snapshots are kept so a rollback from History can try again.
                    error += $" {undo.FailedCount} file(s) could not be restored automatically: {undo.ErrorMessage}." +
                             $" Backups are in {_backupManager.GetBackupDirectory()}.";
                }

                await TryRecordAsync(new PatchHistoryEntry(
                    0, packageId, metadata?.Name ?? packageId, targetApp?.Id ?? targetAppId, targetApp?.Name ?? targetAppId,
                    DateTime.UtcNow, PatchOperationType.Apply, false, error, appliedFiles.ToArray()));
            }

            stages.Add(new InstallationStageResult(InstallationStage.Failed, false, error, [], DateTime.UtcNow));
            _installationRecords[packageId] = stages;
            return new TransactionalInstallResult(false, packageId, stages, backedUpFiles.ToArray(),
                appliedFiles.ToArray(), [], error, rolledBack);
        }
    }

    public async Task<TransactionalInstallResult> RollbackInstallationAsync(string packageId)
    {
        var stages = new List<InstallationStageResult>();
        var state = await GetInstallStateAsync(packageId);
        var snapshots = await _backupManager.GetSnapshotsForPatchAsync(packageId);

        // Snapshots without an install are left by an install whose automatic undo failed.
        if (state == null && snapshots.Count == 0)
        {
            var notInstalled = $"Package '{packageId}' is not installed.";
            stages.Add(new InstallationStageResult(InstallationStage.Failed, false, notInstalled, [], DateTime.UtcNow));
            return new TransactionalInstallResult(false, packageId, stages, [], [], [], notInstalled, false);
        }

        var history = await _historyStore.GetHistoryForPatchAsync(packageId);
        var appId = state?.TargetAppId ?? history.FirstOrDefault()?.TargetAppId ?? string.Empty;
        var appName = state?.TargetAppName ?? history.FirstOrDefault()?.TargetAppName ?? string.Empty;
        var patchName = history.FirstOrDefault()?.PatchName ?? packageId;
        var files = snapshots.Select(s => s.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        RollbackResult result = snapshots.Count == 0
            ? new RollbackResult(true, 0, 0, null)
            : await _backupManager.RollbackAsync(packageId);

        if (!result.Success)
        {
            var error = $"{result.FailedCount} file(s) could not be restored: {result.ErrorMessage}";
            await TryRecordAsync(new PatchHistoryEntry(0, packageId, patchName, appId, appName, DateTime.UtcNow,
                PatchOperationType.Rollback, false, error, files));
            stages.Add(new InstallationStageResult(InstallationStage.Failed, false, error, [], DateTime.UtcNow));
            return new TransactionalInstallResult(false, packageId, stages, [], [], files, error, false);
        }

        await _backupManager.DiscardSnapshotsAsync(packageId);
        await _historyStore.RecordAsync(new PatchHistoryEntry(0, packageId, patchName, appId, appName, DateTime.UtcNow,
            PatchOperationType.Rollback, true, null, files));
        _installationRecords.Remove(packageId);

        stages.Add(new InstallationStageResult(InstallationStage.RolledBack, true, null,
            new() { ["restoredFiles"] = files }, DateTime.UtcNow));
        return new TransactionalInstallResult(true, packageId, stages, [], files, [], null, true);
    }

    public Task<List<InstallationStageResult>> GetInstallationHistoryAsync(string packageId) =>
        Task.FromResult(_installationRecords.TryGetValue(packageId, out var records) ? records : []);

    public async Task<PackageTrustResult> EvaluateTrustAsync(string packageId)
    {
        var metadata = await _repository.GetPackageMetadataAsync(packageId)
            ?? throw new InvalidOperationException($"Package not found: {packageId}");
        return await EvaluateTrustAsync(packageId, metadata);
    }

    public async Task<bool> IsInstalledAsync(string packageId) => await GetInstallStateAsync(packageId) != null;

    private async Task<PackageTrustResult> EvaluateTrustAsync(string packageId, PackageMetadata metadata)
    {
        var keyId = metadata.SignerKeyId;
        if (string.IsNullOrEmpty(keyId))
            return await _trustService.EvaluatePackageTrustAsync(packageId, string.Empty, false, null);

        var publisher = await _trustService.GetPublisherTrustAsync(keyId);
        if (publisher == null || publisher.TrustLevel == PackageTrustLevel.Revoked || publisher.RevokedAt.HasValue)
            return await _trustService.EvaluatePackageTrustAsync(packageId, keyId, true, null);

        if (string.IsNullOrEmpty(publisher.PublicKeyPem))
        {
            return new PackageTrustResult(packageId, PackageTrustLevel.Unknown, keyId, true, null, null,
                $"Publisher '{publisher.PublisherName}' has no public key on record, so the signature cannot be verified.");
        }

        var verification = await _repository.VerifyPackageSignatureAsync(packageId, publisher.PublicKeyPem);
        return await _trustService.EvaluatePackageTrustAsync(packageId, keyId, true,
            verification.IsValid ? null : verification.ErrorMessage ?? "Signature verification failed.");
    }

    private async Task CheckDependenciesAndConflictsAsync(
        string packageId, PatchManifest manifest, InstalledApp targetApp, List<string> installedOnApp)
    {
        var resolution = await _dependencyResolver.ResolveDependenciesAsync(packageId, _repository);
        if (resolution.Status != DependencyResolutionStatus.Resolved)
        {
            throw new InvalidOperationException(resolution.Status switch
            {
                DependencyResolutionStatus.MissingDependency =>
                    $"Missing dependencies: {string.Join(", ", resolution.MissingDependencies)}",
                DependencyResolutionStatus.CircularDependency =>
                    $"Circular dependency detected: {string.Join(" -> ", resolution.CircularDependencyChain)}",
                DependencyResolutionStatus.ConflictDetected =>
                    $"Conflicts detected: {string.Join("; ", resolution.Conflicts.Select(c => $"{c.PackageId1} <-> {c.PackageId2}"))}",
                _ => $"Dependency resolution failed: {resolution.Status}"
            });
        }

        var installed = installedOnApp.ToHashSet(StringComparer.Ordinal);
        var notInstalled = resolution.ResolvedOrder.Where(id => id != packageId && !installed.Contains(id)).ToList();
        if (notInstalled.Count > 0)
            throw new InvalidOperationException(
                $"Required packages are not installed on {targetApp.Name}: {string.Join(", ", notInstalled)}. Install them first.");

        foreach (var other in installedOnApp)
        {
            var otherMetadata = await _repository.GetPackageMetadataAsync(other);
            if (manifest.Conflicts.Contains(other) || (otherMetadata?.Conflicts.Contains(packageId) ?? false))
                throw new InvalidOperationException($"Package conflicts with installed package '{other}'.");
        }
    }

    private async Task CheckFileOwnershipAsync(List<FileChange> changes, List<string> installedOnApp)
    {
        // Rolling back one of two packages that changed the same file would undo both.
        var targets = changes.Select(c => c.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var other in installedOnApp)
        {
            var shared = (await _backupManager.GetSnapshotsForPatchAsync(other))
                .FirstOrDefault(s => targets.Contains(s.FilePath));
            if (shared != null)
                throw new InvalidOperationException(
                    $"{Path.GetFileName(shared.FilePath)} is already changed by installed package '{other}'. Roll that package back first.");
        }
    }

    private async Task<List<FileChange>> PlanChangesAsync(
        string packageId, PatchManifest manifest, InstalledApp targetApp, Dictionary<string, string> payloadHashes)
    {
        var changes = new List<FileChange>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in manifest.Files ?? [])
        {
            var fullPath = ResolveTargetPath(targetApp.InstallPath, file.RelativePath);
            if (!seen.Add(fullPath))
                throw new InvalidOperationException($"{file.RelativePath} is listed more than once in the manifest.");

            var exists = File.Exists(fullPath);
            var current = exists ? await File.ReadAllBytesAsync(fullPath) : null;

            if (!string.IsNullOrEmpty(file.ExpectedHash))
            {
                if (current == null)
                    throw new InvalidOperationException($"{file.RelativePath} was not found in {targetApp.Name}.");
                if (!string.Equals(HashOf(current), file.ExpectedHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        $"{file.RelativePath} is not the version this package was made for.");
            }

            byte[]? newContent;
            switch (file.Operation)
            {
                case PatchOperation.Replace:
                    if (IsExecutable(fullPath))
                        throw new InvalidOperationException($"Packages may not replace executable files: {file.RelativePath}");
                    newContent = await ReadPayloadAsync(packageId, file.RelativePath, payloadHashes)
                        ?? file.PatchData
                        ?? throw new InvalidOperationException($"The package has no content for {file.RelativePath}.");
                    break;

                case PatchOperation.Delete:
                    if (current == null)
                        continue;
                    newContent = null;
                    break;

                case PatchOperation.Patch:
                case PatchOperation.Insert:
                    if (current == null)
                        throw new InvalidOperationException($"{file.RelativePath} was not found in {targetApp.Name}.");
                    if (file.PatchData is not { Length: > 0 } data)
                        throw new InvalidOperationException($"{file.RelativePath}: the patch has no data.");
                    newContent = string.IsNullOrWhiteSpace(file.AnchorPattern)
                        ? file.Operation == PatchOperation.Patch && fullPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                            ? ApplyJsonMergePatch(current, data, file.RelativePath)
                            : throw new InvalidOperationException($"{file.RelativePath}: a binary patch needs an AnchorPattern.")
                        : ApplyAnchoredPatch(current, file, data);
                    break;

                default:
                    throw new InvalidOperationException($"{file.RelativePath}: unsupported operation {file.Operation}.");
            }

            changes.Add(new FileChange(file.RelativePath, fullPath, exists, newContent));
        }

        return changes;
    }

    private async Task<byte[]?> ReadPayloadAsync(string packageId, string relativePath, Dictionary<string, string> payloadHashes)
    {
        var key = relativePath.Replace('\\', '/').TrimStart('/');
        var match = payloadHashes.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
        if (match == null)
            return null;

        await using var stream = await _repository.GetPayloadFileAsync(packageId, match);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        var bytes = buffer.ToArray();
        if (!string.Equals(HashOf(bytes), payloadHashes[match], StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Payload file '{match}' does not match the package metadata.");
        return bytes;
    }

    internal static string ResolveTargetPath(string installPath, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath) || relativePath.Contains(':'))
            throw new InvalidOperationException($"Unsafe file path in package: {relativePath}");

        var root = Path.GetFullPath(installPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                   + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"File path points outside the app's folder: {relativePath}");
        return fullPath;
    }

    private static byte[] ApplyAnchoredPatch(byte[] current, PatchFile file, byte[] data)
    {
        var anchor = ParseAnchor(file.AnchorPattern!);
        var matches = FindAll(current, anchor).Take(2).ToList();
        if (matches.Count == 0)
            throw new InvalidOperationException($"{file.RelativePath}: the anchor pattern was not found.");
        if (matches.Count > 1)
            throw new InvalidOperationException($"{file.RelativePath}: the anchor pattern matches more than one place.");

        var target = (long)matches[0] + file.AnchorOffset;
        if (file.Operation == PatchOperation.Insert)
        {
            if (target < 0 || target > current.Length)
                throw new InvalidOperationException($"{file.RelativePath}: the insert position is outside the file.");
            return [.. current.AsSpan(0, (int)target), .. data, .. current.AsSpan((int)target)];
        }

        if (target < 0 || target + data.Length > current.Length)
            throw new InvalidOperationException($"{file.RelativePath}: the patch would extend past the end of the file.");
        var patched = (byte[])current.Clone();
        data.CopyTo(patched, (int)target);
        return patched;
    }

    /// <summary>Hex bytes separated by spaces or written together; ?? (or ?) matches any byte.</summary>
    internal static byte?[] ParseAnchor(string pattern)
    {
        var result = new List<byte?>();
        foreach (var token in pattern.Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (token == "?")
            {
                result.Add(null);
                continue;
            }
            if (token.Length % 2 != 0)
                throw new InvalidOperationException($"Invalid anchor pattern: {pattern}");
            for (var i = 0; i < token.Length; i += 2)
            {
                var pair = token.Substring(i, 2);
                result.Add(pair == "??" ? null : Convert.ToByte(pair, 16));
            }
        }
        if (result.Count == 0 || result.All(b => b == null))
            throw new InvalidOperationException($"Invalid anchor pattern: {pattern}");
        return [.. result];
    }

    private static IEnumerable<int> FindAll(byte[] haystack, byte?[] needle)
    {
        for (var i = 0; i <= haystack.Length - needle.Length; i++)
        {
            var match = true;
            for (var j = 0; j < needle.Length && match; j++)
                match = needle[j] == null || haystack[i + j] == needle[j];
            if (match)
                yield return i;
        }
    }

    /// <summary>RFC 7386 JSON merge patch: objects merge, null removes, anything else replaces.</summary>
    private static byte[] ApplyJsonMergePatch(byte[] current, byte[] patch, string relativePath)
    {
        var options = new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
        JsonNode? target, patchNode;
        try
        {
            target = JsonNode.Parse(StripBom(current), documentOptions: options);
            patchNode = JsonNode.Parse(StripBom(patch), documentOptions: options);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"{relativePath}: not valid JSON ({ex.Message}).");
        }

        var merged = Merge(target, patchNode);
        return Encoding.UTF8.GetBytes(merged?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? "null");

        static JsonNode? Merge(JsonNode? target, JsonNode? patch)
        {
            if (patch is not JsonObject patchObject)
                return patch?.DeepClone();

            var targetObject = target as JsonObject ?? new JsonObject();
            foreach (var (name, value) in patchObject)
            {
                if (value == null)
                    targetObject.Remove(name);
                else if (value is JsonObject && targetObject[name] is JsonObject child)
                    Merge(child, value);
                else
                    targetObject[name] = Merge(null, value);
            }
            return targetObject;
        }

        static byte[] StripBom(byte[] bytes) =>
            bytes is [0xEF, 0xBB, 0xBF, ..] ? bytes[3..] : bytes;
    }

    private async Task<InstallState?> GetInstallStateAsync(string packageId)
    {
        var latest = (await _historyStore.GetHistoryForPatchAsync(packageId))
            .Where(h => h.Success && h.Operation is PatchOperationType.Apply or PatchOperationType.Rollback)
            .MaxBy(h => h.Id);
        return latest?.Operation == PatchOperationType.Apply
            ? new InstallState(latest.TargetAppId, latest.TargetAppName)
            : null;
    }

    private async Task<List<string>> GetInstalledPackagesAsync(string appId) =>
        (await _historyStore.GetHistoryForAppAsync(appId))
            .Where(h => h.Success && h.Operation is PatchOperationType.Apply or PatchOperationType.Rollback)
            .GroupBy(h => h.PatchId)
            .Select(g => g.MaxBy(h => h.Id)!)
            .Where(h => h.Operation == PatchOperationType.Apply)
            .Select(h => h.PatchId)
            .ToList();

    private async Task TryRecordAsync(PatchHistoryEntry entry)
    {
        try
        {
            await _historyStore.RecordAsync(entry);
        }
        catch
        {
            // The failure being reported matters more than its history entry.
        }
    }

    private static bool IsExecutable(string path) =>
        ExecutableExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private static string HashOf(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
