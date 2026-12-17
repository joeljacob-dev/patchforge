namespace PatchForge.Core.Models;

public enum PatchCategory
{
    Customization,
    FunctionalityExtension,
    BinaryModification
}

public enum PatchStatus
{
    Available,
    Installed,
    Failed,
    RolledBack
}

public enum CompatibilityStatus
{
    Compatible,
    Experimental,
    Incompatible,
    Unknown
}

public record InstalledApp(
    string Id,
    string Name,
    string Version,
    string Publisher,
    string InstallPath,
    string ExecutablePath,
    bool IsStoreApp,
    string? UninstallString = null);

public record PatchManifest(
    string Id,
    string Name,
    string Version,
    PatchCategory Category,
    string Description,
    string Author,
    string? SourceUrl,
    string TargetAppId,
    string TargetAppName,
    string MinTargetVersion,
    string MaxTargetVersion,
    string[] Dependencies,
    string[] Conflicts,
    PatchFile[] Files,
    PatchHook[] Hooks,
    JsonSchema ConfigSchema,
    string ManifestHash,
    DateTime CreatedAt,
    string License);

public record PatchFile(
    string RelativePath,
    string ExpectedHash,
    string? AnchorPattern,
    int AnchorOffset,
    byte[]? PatchData,
    PatchOperation Operation);

public enum PatchOperation
{
    Replace,
    Insert,
    Delete,
    Patch
}

public record PatchHook(
    string TargetModule,
    string TargetFunction,
    HookType Type,
    byte[] DetourBytes,
    string? ConfigPath);

public enum HookType
{
    Inline,
    IAT,
    EAT
}

public record JsonSchema(
    string Type,
    Dictionary<string, JsonProperty> Properties,
    string[] Required);

public record JsonProperty(
    string Type,
    string? Description,
    object? Default,
    string[]? Enum);

public record CompatibilityResult(
    CompatibilityStatus Status,
    string Reason,
    string CurrentVersion,
    string RequiredVersion);

public record PatchApplyResult(
    bool Success,
    string PatchId,
    string[] BackedUpFiles,
    string[] AppliedFiles,
    string[] FailedFiles,
    string? ErrorMessage);

public record PatchHistoryEntry(
    long Id,
    string PatchId,
    string PatchName,
    string TargetAppId,
    string TargetAppName,
    DateTime Timestamp,
    PatchOperationType Operation,
    bool Success,
    string? ErrorMessage,
    string[] AffectedFiles);

public enum PatchOperationType
{
    Apply,
    Rollback,
    Update
}