using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.Core.Packaging;

public class ZipPackageWriter : IPackageWriter
{
    private const string ManifestEntry = "manifest.json";
    private const string MetadataEntry = "metadata.json";
    private const string PayloadPrefix = "payload/";
    private const string PackageDescriptorEntry = "_package.json";
    private const string SignatureEntry = "_signature.sig";
    private const string FormatVersion = "1";

    private readonly IPackageSigningService? _signingService;

    public ZipPackageWriter() : this(null) { }

    public ZipPackageWriter(IPackageSigningService? signingService)
    {
        _signingService = signingService;
    }

    public async Task<string> CreatePackageAsync(
        PatchManifest manifest,
        PackageMetadata metadata,
        Dictionary<string, byte[]> payloadFiles,
        string outputDirectory,
        string? privateKeyBase64 = null)
    {
        if (!Directory.Exists(outputDirectory))
            Directory.CreateDirectory(outputDirectory);

        var packageFileName = $"{metadata.PackageId}_{metadata.Version}.pfpkg";
        var packagePath = Path.Combine(outputDirectory, packageFileName);

        // Validate payload files for security
        ValidatePayloadFiles(payloadFiles);

        // The signature covers entry contents but not entry names, so the signed metadata
        // binds each payload path to its hash; the installer refuses payloads that don't match.
        metadata = metadata with
        {
            PayloadFiles = payloadFiles.Keys.Select(SanitizePayloadPath).ToArray(),
            PayloadHashes = payloadFiles.ToDictionary(
                p => SanitizePayloadPath(p.Key),
                p => Convert.ToHexString(SHA256.HashData(p.Value)).ToLowerInvariant())
        };

        using var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create);

        // Write manifest
        var manifestJson = JsonSerializer.Serialize(manifest, JsonOptions);
        var manifestEntry = archive.CreateEntry(ManifestEntry, CompressionLevel.Optimal);
        using (var manifestStream = manifestEntry.Open())
        using (var writer = new StreamWriter(manifestStream))
        {
            await writer.WriteAsync(manifestJson);
        }

        // Write metadata
        var metadataJson = JsonSerializer.Serialize(metadata, JsonOptions);
        var metadataEntry = archive.CreateEntry(MetadataEntry, CompressionLevel.Optimal);
        using (var metadataStream = metadataEntry.Open())
        using (var writer = new StreamWriter(metadataStream))
        {
            await writer.WriteAsync(metadataJson);
        }

        // Write package descriptor
        var descriptor = new
        {
            format = "patchforge",
            version = FormatVersion,
            createdAt = DateTime.UtcNow,
            payloadCount = payloadFiles.Count,
            totalSize = payloadFiles.Values.Sum(b => b.Length)
        };
        var descriptorJson = JsonSerializer.Serialize(descriptor, JsonOptions);
        var descriptorEntry = archive.CreateEntry(PackageDescriptorEntry, CompressionLevel.Optimal);
        using (var descriptorStream = descriptorEntry.Open())
        using (var writer = new StreamWriter(descriptorStream))
        {
            await writer.WriteAsync(descriptorJson);
        }

        // Write payload files
        foreach (var (filePath, fileData) in payloadFiles)
        {
            var safePath = SanitizePayloadPath(filePath);
            var entryPath = $"{PayloadPrefix}{safePath}";
            var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
            using var entryStream = entry.Open();
            await entryStream.WriteAsync(fileData, 0, fileData.Length);
        }

        archive.Dispose();

        // Sign the package if a private key is provided
        if (!string.IsNullOrWhiteSpace(privateKeyBase64) && _signingService != null)
        {
            // Compute hash of concatenated entry contents (manifest + metadata + descriptor + payload files)
            // This is independent of ZIP file structure/compression
            using var hashStream = new MemoryStream();
            using (var readArchive = ZipFile.OpenRead(packagePath))
            {
                foreach (var entry in readArchive.Entries)
                {
                    if (entry.FullName.Equals(SignatureEntry, StringComparison.OrdinalIgnoreCase))
                        continue;
                    using var entryStream = entry.Open();
                    await entryStream.CopyToAsync(hashStream);
                }
            }
            hashStream.Flush();

            var packageHash = Convert.ToHexString(SHA256.HashData(hashStream.ToArray())).ToLowerInvariant();
            var signature = _signingService.SignPackageHash(packageHash, privateKeyBase64);

            // Re-open archive to add signature entry
            using var archive2 = ZipFile.Open(packagePath, ZipArchiveMode.Update);
            var signatureEntry = archive2.CreateEntry(SignatureEntry, CompressionLevel.NoCompression);
            using var signatureStream = signatureEntry.Open();
            using (var writer = new StreamWriter(signatureStream, new UTF8Encoding(false)))
            {
                await writer.WriteAsync(signature);
            }
        }

        return packagePath;
    }

    private static void ValidatePayloadFiles(Dictionary<string, byte[]> payloadFiles)
    {
        foreach (var filePath in payloadFiles.Keys)
        {
            var safePath = SanitizePayloadPath(filePath);
            if (safePath != filePath)
                throw new ArgumentException($"Unsafe payload path: {filePath}");

            if (IsExecutableExtension(safePath))
                throw new ArgumentException($"Executable payload not allowed: {safePath}");
        }

        if (payloadFiles.Count > 1000)
            throw new ArgumentException("Too many payload files");

        var totalSize = payloadFiles.Values.Sum(b => b.Length);
        if (totalSize > 100L * 1024 * 1024)
            throw new ArgumentException("Package payload exceeds 100 MB");
    }

    private static string SanitizePayloadPath(string payloadPath)
    {
        var safePath = payloadPath.Replace('\\', '/');
        if (safePath.StartsWith('/')) safePath = safePath[1..];
        if (safePath.Contains(".."))
            throw new ArgumentException($"Path traversal in payload path: {payloadPath}");
        return safePath;
    }

    private static bool IsExecutableExtension(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".exe" or ".com" or ".bat" or ".cmd" or ".ps1" or ".vbs" or ".js" or ".sys";
    }

    private static async Task<string> ComputeFileHashAsync(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = await sha256.ComputeHashAsync(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
        WriteIndented = true
    };
}
