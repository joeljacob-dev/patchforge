namespace PatchForge.Core.Models;

public enum PackageFormatVersion
{
    V1 = 1
}

public record PackageMetadata(
    string PackageId,
    string Name,
    string Version,
    string Description,
    string Author,
    string? SourceUrl,
    string License,
    string[] RequiredPermissions,
    bool BackupRequired,
    string RollbackStrategy,
    string FormatVersion,
    DateTime CreatedAt,
    string PackageHash,
    string[] TargetAppIds,
    string[] TargetAppNames,
    string MinTargetVersion,
    string MaxTargetVersion,
    PatchCategory Category,
    string[] Dependencies,
    string[] Conflicts,
    string[] PayloadFiles,
    Dictionary<string, string> PayloadHashes,
    string? Signature,
    string? SignerKeyId,
    string? SignatureAlgorithm,
    DateTime? SignedAt);

public record PackageEntry(
    string Name,
    long Size,
    string Hash,
    bool IsExecutable);

public record PackageValidationResult(
    bool IsValid,
    List<string> Errors,
    List<string> Warnings);

public record SignatureVerificationResult(
    bool IsValid,
    string SignerKeyId,
    string? ErrorMessage);

public interface IPackageReader
{
    Task<PackageMetadata> ReadMetadataAsync(string packagePath);
    Task<PatchManifest> ReadManifestAsync(string packagePath);
    Task<Stream> ReadPayloadFileAsync(string packagePath, string payloadPath);
    Task<List<PackageEntry>> ListPayloadFilesAsync(string packagePath);
    Task<PackageValidationResult> ValidateAsync(string packagePath);
    Task<SignatureVerificationResult> VerifyPackageSignatureAsync(string packagePath, string publicKeyBase64);
    Task ExtractPayloadAsync(string packagePath, string destinationDirectory);
}

public interface IPackageWriter
{
    Task<string> CreatePackageAsync(
        PatchManifest manifest,
        PackageMetadata metadata,
        Dictionary<string, byte[]> payloadFiles,
        string outputDirectory,
        string? privateKeyBase64 = null);
}
