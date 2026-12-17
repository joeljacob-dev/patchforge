using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.Tests;

public class PackageFormatTests
{
    private readonly string _tempDir;
    private readonly IPackageWriter _writer;
    private readonly IPackageReader _reader;

    public PackageFormatTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"pkg_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _writer = new ZipPackageWriter();
        _reader = new ZipPackageReader();
    }

    [Fact]
    public async Task CreatePackage_ValidManifestAndMetadata_Success()
    {
        // Arrange
        var manifest = CreateTestManifest();
        var metadata = CreateTestMetadata();
        var payloadFiles = new Dictionary<string, byte[]>
        {
            ["resources/theme.dll"] = [0x01, 0x02, 0x03],
            ["resources/config.json"] = System.Text.Encoding.UTF8.GetBytes("{\"theme\":\"dark\"}")
        };

        // Act
        var packagePath = await _writer.CreatePackageAsync(manifest, metadata, payloadFiles, _tempDir);

        // Assert
        Assert.True(File.Exists(packagePath));
        Assert.EndsWith(".pfpkg", packagePath);

        // Verify package contents
        using var archive = ZipFile.OpenRead(packagePath);
        Assert.Contains(archive.Entries, e => e.Name == "manifest.json");
        Assert.Contains(archive.Entries, e => e.Name == "metadata.json");
        Assert.Contains(archive.Entries, e => e.Name == "_package.json");
        Assert.Contains(archive.Entries, e => e.FullName == "payload/resources/theme.dll");
        Assert.Contains(archive.Entries, e => e.FullName == "payload/resources/config.json");
    }

    [Fact]
    public async Task CreatePackage_PathTraversalPayload_ThrowsException()
    {
        // Arrange
        var manifest = CreateTestManifest();
        var metadata = CreateTestMetadata();
        var payloadFiles = new Dictionary<string, byte[]>
        {
            ["../../../windows/system32/malicious.dll"] = [0x01]
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _writer.CreatePackageAsync(manifest, metadata, payloadFiles, _tempDir));
    }

    [Fact]
    public async Task CreatePackage_ExecutablePayload_ThrowsException()
    {
        // Arrange
        var manifest = CreateTestManifest();
        var metadata = CreateTestMetadata();
        var payloadFiles = new Dictionary<string, byte[]>
        {
            ["tools/malicious.exe"] = [0x4D, 0x5A]
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _writer.CreatePackageAsync(manifest, metadata, payloadFiles, _tempDir));
    }

    [Fact]
    public async Task ReadMetadata_ValidPackage_ReturnsMetadata()
    {
        // Arrange
        var manifest = CreateTestManifest();
        var metadata = CreateTestMetadata();
        var payloadFiles = new Dictionary<string, byte[]>
        {
            ["resources/theme.dll"] = [0x01, 0x02, 0x03]
        };
        var packagePath = await _writer.CreatePackageAsync(manifest, metadata, payloadFiles, _tempDir);

        // Act
        var result = await _reader.ReadMetadataAsync(packagePath);

        // Assert
        Assert.Equal(metadata.PackageId, result.PackageId);
        Assert.Equal(metadata.Name, result.Name);
        Assert.Equal(metadata.Version, result.Version);
        Assert.Equal(metadata.Author, result.Author);
        Assert.Equal(metadata.License, result.License);
    }

    [Fact]
    public async Task ReadManifest_ValidPackage_ReturnsManifest()
    {
        // Arrange
        var manifest = CreateTestManifest();
        var metadata = CreateTestMetadata();
        var payloadFiles = new Dictionary<string, byte[]>
        {
            ["resources/theme.dll"] = [0x01, 0x02, 0x03]
        };
        var packagePath = await _writer.CreatePackageAsync(manifest, metadata, payloadFiles, _tempDir);

        // Act
        var result = await _reader.ReadManifestAsync(packagePath);

        // Assert
        Assert.Equal(manifest.Id, result.Id);
        Assert.Equal(manifest.Name, result.Name);
        Assert.Equal(manifest.Version, result.Version);
        Assert.Equal(manifest.Category, result.Category);
    }

    [Fact]
    public async Task ValidatePackage_ValidPackage_ReturnsValid()
    {
        // Arrange
        var manifest = CreateTestManifest();
        var metadata = CreateTestMetadata();
        var payloadFiles = new Dictionary<string, byte[]>
        {
            ["resources/theme.dll"] = [0x01, 0x02, 0x03]
        };
        var packagePath = await _writer.CreatePackageAsync(manifest, metadata, payloadFiles, _tempDir);

        // Act
        var result = await _reader.ValidateAsync(packagePath);

        // Assert
        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public async Task ValidatePackage_NonexistentFile_ReturnsInvalid()
    {
        // Act
        var result = await _reader.ValidateAsync(@"C:\nonexistent\package.pfpkg");

        // Assert
        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public async Task ListPayloadFiles_ValidPackage_ReturnsEntries()
    {
        // Arrange
        var manifest = CreateTestManifest();
        var metadata = CreateTestMetadata();
        var payloadFiles = new Dictionary<string, byte[]>
        {
            ["resources/theme.dll"] = [0x01, 0x02, 0x03],
            ["resources/config.json"] = [0x04, 0x05]
        };
        var packagePath = await _writer.CreatePackageAsync(manifest, metadata, payloadFiles, _tempDir);

        // Act
        var entries = await _reader.ListPayloadFilesAsync(packagePath);

        // Assert
        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e => e.Name == "resources/theme.dll");
        Assert.Contains(entries, e => e.Name == "resources/config.json");
        Assert.All(entries, e => Assert.NotEmpty(e.Hash));
    }

    [Fact]
    public async Task ExtractPayload_ValidPackage_ExtractsFiles()
    {
        // Arrange
        var manifest = CreateTestManifest();
        var metadata = CreateTestMetadata();
        var payloadFiles = new Dictionary<string, byte[]>
        {
            ["resources/theme.dll"] = [0x01, 0x02, 0x03]
        };
        var packagePath = await _writer.CreatePackageAsync(manifest, metadata, payloadFiles, _tempDir);
        var extractDir = Path.Combine(_tempDir, "extracted");

        // Act
        await _reader.ExtractPayloadAsync(packagePath, extractDir);

        // Assert
        var extractedFile = Path.Combine(extractDir, "resources", "theme.dll");
        Assert.True(File.Exists(extractedFile));
        var content = await File.ReadAllBytesAsync(extractedFile);
        Assert.Equal([0x01, 0x02, 0x03], content);
    }

    [Fact]
    public async Task ValidatePackage_PathTraversalEntry_ReturnsInvalid()
    {
        // Arrange - create a ZIP with path traversal manually
        var packagePath = Path.Combine(_tempDir, "traversal.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("../windows/system32/malicious.dll");
            archive.CreateEntry("manifest.json");
            archive.CreateEntry("metadata.json");
        }

        // Act
        var result = await _reader.ValidateAsync(packagePath);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Path traversal"));
    }

    [Fact]
    public async Task ValidatePackage_DuplicateEntry_ReturnsInvalid()
    {
        // Arrange - create a ZIP with duplicate entries
        var packagePath = Path.Combine(_tempDir, "duplicate.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("manifest.json");
            archive.CreateEntry("manifest.json"); // Duplicate
        }

        // Act
        var result = await _reader.ValidateAsync(packagePath);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Duplicate"));
    }

    private static PatchManifest CreateTestManifest()
    {
        var hash = "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0";
        return new PatchManifest(
            Id: "test-pkg-001",
            Name: "Test Package",
            Version: "1.0.0",
            Category: PatchCategory.Customization,
            Description: "Test package",
            Author: "Test Author",
            SourceUrl: null,
            TargetAppId: "test-app",
            TargetAppName: "Test App",
            MinTargetVersion: "1.0.0",
            MaxTargetVersion: "2.0.0",
            Dependencies: [],
            Conflicts: [],
            Files: [
                new PatchFile(
                    RelativePath: "resources/theme.dll",
                    ExpectedHash: hash,
                    AnchorPattern: null,
                    AnchorOffset: 0,
                    PatchData: [0x01, 0x02, 0x03],
                    Operation: PatchOperation.Replace)
            ],
            Hooks: [],
            ConfigSchema: null,
            ManifestHash: "",
            CreatedAt: DateTime.UtcNow,
            License: "MIT");
    }

    private static PackageMetadata CreateTestMetadata()
    {
        var hash = ComputeHash("test content");
        return new PackageMetadata(
            PackageId: "test-pkg-001",
            Name: "Test Package",
            Version: "1.0.0",
            Description: "Test package metadata",
            Author: "Test Author",
            SourceUrl: null,
            License: "MIT",
            RequiredPermissions: [],
            BackupRequired: true,
            RollbackStrategy: "restore-original-file",
            FormatVersion: "1",
            CreatedAt: DateTime.UtcNow,
            PackageHash: hash,
            Signature: null,
            SignerKeyId: null,
            SignatureAlgorithm: null,
            SignedAt: null,
            TargetAppIds: ["test-app"],
            TargetAppNames: ["Test App"],
            MinTargetVersion: "1.0.0",
            MaxTargetVersion: "2.0.0",
            Category: PatchCategory.Customization,
            Dependencies: [],
            Conflicts: [],
            PayloadFiles: ["resources/theme.dll"],
            PayloadHashes: new Dictionary<string, string> { ["resources/theme.dll"] = hash });
    }

    private static string ComputeHash(string content)
    {
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, true);
        }
        catch { }
    }
}
