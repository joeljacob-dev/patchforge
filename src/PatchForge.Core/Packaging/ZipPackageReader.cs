using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.Core.Packaging;

public class ZipPackageReader : IPackageReader
{
    private const string ManifestEntry = "manifest.json";
    private const string MetadataEntry = "metadata.json";
    private const string PayloadPrefix = "payload/";
    private const string PackageDescriptorEntry = "_package.json";
    private const string SignatureEntry = "_signature.sig";
    private const long MaxPackageSize = 100L * 1024 * 1024; // 100 MB
    private const int MaxFileCount = 1000;
    private const long MaxUncompressedSize = 100L * 1024 * 1024; // 100 MB decompression bomb limit

    private readonly IPackageSigningService? _signingService;

    public ZipPackageReader() : this(null) { }

    public ZipPackageReader(IPackageSigningService? signingService)
    {
        _signingService = signingService;
    }

    public async Task<PackageMetadata> ReadMetadataAsync(string packagePath)
    {
        if (!File.Exists(packagePath))
            throw new FileNotFoundException($"Package not found: {packagePath}");

        using var archive = ZipFile.OpenRead(packagePath);
        var metadataEntry = archive.GetEntry(MetadataEntry);
        if (metadataEntry == null)
            throw new InvalidDataException("Package missing metadata.json");

        using var stream = metadataEntry.Open();
        using var reader = new StreamReader(stream);
        var json = await reader.ReadToEndAsync();
        return JsonSerializer.Deserialize<PackageMetadata>(json, JsonOptions)
            ?? throw new InvalidDataException("Invalid metadata.json");
    }

    public async Task<PatchManifest> ReadManifestAsync(string packagePath)
    {
        if (!File.Exists(packagePath))
            throw new FileNotFoundException($"Package not found: {packagePath}");

        using var archive = ZipFile.OpenRead(packagePath);
        var manifestEntry = archive.GetEntry(ManifestEntry);
        if (manifestEntry == null)
            throw new InvalidDataException("Package missing manifest.json");

        using var stream = manifestEntry.Open();
        using var reader = new StreamReader(stream);
        var json = await reader.ReadToEndAsync();
        return JsonSerializer.Deserialize<PatchManifest>(json, JsonOptions)
            ?? throw new InvalidDataException("Invalid manifest.json");
    }

    public async Task<Stream> ReadPayloadFileAsync(string packagePath, string payloadPath)
    {
        if (!File.Exists(packagePath))
            throw new FileNotFoundException($"Package not found: {packagePath}");

        var safePath = SanitizePayloadPath(payloadPath);
        using var archive = ZipFile.OpenRead(packagePath);
        var entry = archive.GetEntry($"{PayloadPrefix}{safePath}");
        if (entry == null)
            throw new FileNotFoundException($"Payload file not found: {payloadPath}");

        var memoryStream = new MemoryStream();
        using (var entryStream = entry.Open())
        {
            await entryStream.CopyToAsync(memoryStream);
        }
        memoryStream.Position = 0;
        return memoryStream;
    }

    public async Task<List<PackageEntry>> ListPayloadFilesAsync(string packagePath)
    {
        var entries = new List<PackageEntry>();
        using var archive = ZipFile.OpenRead(packagePath);

        foreach (var entry in archive.Entries)
        {
            if (!entry.FullName.StartsWith(PayloadPrefix, StringComparison.OrdinalIgnoreCase))
                continue;

            var relativePath = entry.FullName[PayloadPrefix.Length..];
            if (string.IsNullOrEmpty(relativePath)) continue;

            using var stream = entry.Open();
            using var sha256 = SHA256.Create();
            var hashBytes = await sha256.ComputeHashAsync(stream);
            var hash = Convert.ToHexString(hashBytes).ToLowerInvariant();

            entries.Add(new PackageEntry(
                relativePath,
                entry.Length,
                hash,
                IsExecutableExtension(relativePath)));
        }

        return entries;
    }

    public async Task<PackageValidationResult> ValidateAsync(string packagePath)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (!File.Exists(packagePath))
        {
            errors.Add($"Package not found: {packagePath}");
            return new PackageValidationResult(false, errors, warnings);
        }

        var fileInfo = new FileInfo(packagePath);
        if (fileInfo.Length > MaxPackageSize)
        {
            errors.Add($"Package exceeds maximum size ({MaxPackageSize / (1024 * 1024)} MB)");
        }

        try
        {
            using var archive = ZipFile.OpenRead(packagePath);

            if (archive.Entries.Count > MaxFileCount)
            {
                errors.Add($"Package contains too many entries ({archive.Entries.Count} > {MaxFileCount})");
            }

            // Check for path traversal
            foreach (var entry in archive.Entries)
            {
                var fullPath = entry.FullName;
                if (fullPath.Contains("..") || Path.IsPathRooted(fullPath))
                {
                    errors.Add($"Path traversal detected: {fullPath}");
                }
            }

            // Check for duplicate entries
            var entryNames = archive.Entries.Select(e => e.FullName.ToLowerInvariant()).ToList();
            var duplicates = entryNames.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key);
            foreach (var dup in duplicates)
            {
                errors.Add($"Duplicate entry: {dup}");
            }

            // Check for symlinks (not supported by .NET ZipFile, but check entry attributes)
            foreach (var entry in archive.Entries)
            {
                // External attributes high bytes indicate Unix permissions; symlink bit check
                var externalAttrs = entry.ExternalAttributes;
                if ((externalAttrs & 0xA0000000) == 0xA0000000) // S_IFLNK
                {
                    errors.Add($"Symbolic link detected: {entry.FullName}");
                }
            }

            // Decompression bomb check: sum of uncompressed sizes
            long totalUncompressedSize = 0;
            foreach (var entry in archive.Entries)
            {
                totalUncompressedSize += entry.Length;
                if (totalUncompressedSize > MaxUncompressedSize)
                {
                    errors.Add($"Package exceeds maximum uncompressed size ({MaxUncompressedSize / (1024 * 1024)} MB)");
                    break;
                }
            }

            // Executables in payload are now errors, not warnings
            foreach (var entry in archive.Entries)
            {
                if (entry.FullName.StartsWith(PayloadPrefix, StringComparison.OrdinalIgnoreCase)
                    && IsExecutableExtension(entry.FullName))
                {
                    errors.Add($"Executable file in payload: {entry.FullName}");
                }
            }

            // Try reading manifest and metadata
            try
            {
                var manifest = await ReadManifestAsync(packagePath);
                if (string.IsNullOrWhiteSpace(manifest.Id))
                    errors.Add("Manifest missing Id");
                if (string.IsNullOrWhiteSpace(manifest.Version))
                    errors.Add("Manifest missing Version");
            }
            catch (Exception ex)
            {
                errors.Add($"Invalid manifest: {ex.Message}");
            }

            try
            {
                var metadata = await ReadMetadataAsync(packagePath);
                if (string.IsNullOrWhiteSpace(metadata.PackageId))
                    errors.Add("Metadata missing PackageId");
            }
            catch (Exception ex)
            {
                errors.Add($"Invalid metadata: {ex.Message}");
            }

            // Check for signature entry
            var signatureEntry = archive.GetEntry(SignatureEntry);
            if (signatureEntry == null)
            {
                warnings.Add("Package is not signed (missing signature)");
            }
        }
        catch (InvalidDataException ex)
        {
            errors.Add($"Invalid ZIP archive: {ex.Message}");
        }
        catch (Exception ex)
        {
            errors.Add($"Validation error: {ex.Message}");
        }

        return new PackageValidationResult(errors.Count == 0, errors, warnings);
    }

    public async Task<SignatureVerificationResult> VerifyPackageSignatureAsync(string packagePath, string publicKeyBase64)
    {
        if (string.IsNullOrWhiteSpace(publicKeyBase64))
            return new SignatureVerificationResult(false, string.Empty, "Public key cannot be empty.");

        if (_signingService == null)
            return new SignatureVerificationResult(false, string.Empty, "Signing service not available.");

        // Read signature from package
        string? signatureBase64;
        using (var archive = ZipFile.OpenRead(packagePath))
        {
            var signatureEntry = archive.GetEntry(SignatureEntry);
            if (signatureEntry == null)
                return new SignatureVerificationResult(false, string.Empty, "Package is not signed.");

            using var stream = signatureEntry.Open();
            using var reader = new StreamReader(stream, new UTF8Encoding(false));
            signatureBase64 = await reader.ReadToEndAsync();
        }

        if (string.IsNullOrWhiteSpace(signatureBase64))
            return new SignatureVerificationResult(false, string.Empty, "Signature is empty.");

        // Compute package hash from concatenated entry contents (excluding signature entry)
        // This matches the approach used in ZipPackageWriter.CreatePackageAsync
        string packageHash;
        using (var hashStream = new MemoryStream())
        {
            using (var sourceArchive = ZipFile.OpenRead(packagePath))
            {
                foreach (var entry in sourceArchive.Entries)
                {
                    if (entry.FullName.Equals(SignatureEntry, StringComparison.OrdinalIgnoreCase))
                        continue;

                    using var entryStream = entry.Open();
                    await entryStream.CopyToAsync(hashStream);
                }
            }
            hashStream.Flush();

            var hashBytes = SHA256.HashData(hashStream.ToArray());
            packageHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
        }

        return _signingService.VerifySignature(packageHash, signatureBase64, publicKeyBase64);
    }

    public async Task ExtractPayloadAsync(string packagePath, string destinationDirectory)
    {
        if (!Directory.Exists(destinationDirectory))
            Directory.CreateDirectory(destinationDirectory);

        var absDestDir = Path.GetFullPath(destinationDirectory);

        using var archive = ZipFile.OpenRead(packagePath);
        foreach (var entry in archive.Entries)
        {
            if (!entry.FullName.StartsWith(PayloadPrefix, StringComparison.OrdinalIgnoreCase))
                continue;

            var relativePath = entry.FullName[PayloadPrefix.Length..];
            if (string.IsNullOrEmpty(relativePath)) continue;

            // Path traversal check
            var destPath = Path.GetFullPath(Path.Combine(absDestDir, relativePath));
            if (!destPath.StartsWith(absDestDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                && destPath != absDestDir)
            {
                throw new InvalidDataException($"Path traversal in payload: {relativePath}");
            }

            // Symlink check
            var externalAttrs = entry.ExternalAttributes;
            if ((externalAttrs & 0xA0000000) == 0xA0000000)
            {
                throw new InvalidDataException($"Symbolic link detected: {entry.FullName}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
            entry.ExtractToFile(destPath, true);
        }
    }

    private static string SanitizePayloadPath(string payloadPath)
    {
        var safePath = payloadPath.Replace('\\', '/');
        if (safePath.StartsWith('/')) safePath = safePath[1..];
        if (safePath.Contains(".."))
            throw new InvalidDataException($"Path traversal in payload path: {payloadPath}");
        return safePath;
    }

    private static bool IsExecutableExtension(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".exe" or ".com" or ".bat" or ".cmd" or ".ps1" or ".vbs" or ".js" or ".sys";
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };
}
