using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.Tests;

public class RepositoryTests
{
    private readonly string _tempDir;
    private readonly string _dbPath;
    private readonly PatchForgeDbContext _dbContext;
    private readonly IPackageReader _packageReader;
    private readonly IPackageWriter _packageWriter;
    private readonly IPatchRepository _repository;

    public RepositoryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"repo_test_{Guid.NewGuid():N}");
        _dbPath = Path.Combine(Path.GetTempPath(), $"repo_db_{Guid.NewGuid():N}.db");
        Directory.CreateDirectory(_tempDir);

        var options = new DbContextOptionsBuilder<PatchForgeDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _dbContext = new PatchForgeDbContext(options);
        _dbContext.Database.EnsureCreated();

        _packageReader = new ZipPackageReader();
        _packageWriter = new ZipPackageWriter();
        _repository = new LocalPatchRepository(_dbContext, _packageReader, _tempDir);
    }

    [Fact]
    public async Task ImportPackage_ValidPackage_Success()
    {
        // Arrange
        var packagePath = await CreateTestPackageAsync("repo-pkg-001", "Repo Test Package", "1.0.0");

        // Act
        var result = await _repository.ImportPackageAsync(packagePath);

        // Assert
        Assert.True(result.Success);
        Assert.Equal("repo-pkg-001", result.PackageId);
        Assert.True(await _repository.PackageExistsAsync("repo-pkg-001"));
    }

    [Fact]
    public async Task ImportPackage_DuplicatePackage_Fails()
    {
        // Arrange
        var packagePath = await CreateTestPackageAsync("repo-pkg-dup", "Dup Package", "1.0.0");
        await _repository.ImportPackageAsync(packagePath);

        // Act
        var result = await _repository.ImportPackageAsync(packagePath);

        // Assert
        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("already exists"));
    }

    [Fact]
    public async Task ImportPackage_InvalidPackage_Fails()
    {
        // Arrange - create an invalid package (missing manifest)
        var packagePath = Path.Combine(_tempDir, "invalid.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("metadata.json");
        }

        // Act
        var result = await _repository.ImportPackageAsync(packagePath);

        // Assert
        Assert.False(result.Success);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public async Task GetPackageMetadata_ExistingPackage_ReturnsMetadata()
    {
        // Arrange
        var packagePath = await CreateTestPackageAsync("repo-pkg-meta", "Meta Package", "2.0.0");
        await _repository.ImportPackageAsync(packagePath);

        // Act
        var metadata = await _repository.GetPackageMetadataAsync("repo-pkg-meta");

        // Assert
        Assert.NotNull(metadata);
        Assert.Equal("repo-pkg-meta", metadata.PackageId);
        Assert.Equal("Meta Package", metadata.Name);
    }

    [Fact]
    public async Task GetPackageMetadata_NonexistentPackage_ReturnsNull()
    {
        // Act
        var metadata = await _repository.GetPackageMetadataAsync("nonexistent");

        // Assert
        Assert.Null(metadata);
    }

    [Fact]
    public async Task ListPackages_ImportedPackages_ReturnsAll()
    {
        // Arrange
        await CreateTestPackageAsync("repo-pkg-list-1", "List Package 1", "1.0.0");
        await CreateTestPackageAsync("repo-pkg-list-2", "List Package 2", "1.0.0");
        await _repository.ImportPackageAsync(Path.Combine(_tempDir, "repo-pkg-list-1_1.0.0.pfpkg"));
        await _repository.ImportPackageAsync(Path.Combine(_tempDir, "repo-pkg-list-2_1.0.0.pfpkg"));

        // Act
        var packages = await _repository.ListPackagesAsync();

        // Assert
        Assert.Equal(2, packages.Count);
        Assert.Contains(packages, p => p.PackageId == "repo-pkg-list-1");
        Assert.Contains(packages, p => p.PackageId == "repo-pkg-list-2");
    }

    [Fact]
    public async Task SearchPackages_QueryMatching_ReturnsFiltered()
    {
        // Arrange
        await CreateTestPackageAsync("search-pkg-alpha", "Alpha Patch", "1.0.0");
        await CreateTestPackageAsync("search-pkg-beta", "Beta Patch", "1.0.0");
        await _repository.ImportPackageAsync(Path.Combine(_tempDir, "search-pkg-alpha_1.0.0.pfpkg"));
        await _repository.ImportPackageAsync(Path.Combine(_tempDir, "search-pkg-beta_1.0.0.pfpkg"));

        // Act
        var results = await _repository.SearchPackagesAsync("alpha");

        // Assert
        Assert.Single(results);
        Assert.Equal("search-pkg-alpha", results[0].PackageId);
    }

    [Fact]
    public async Task RemovePackage_ExistingPackage_Success()
    {
        // Arrange
        var packagePath = await CreateTestPackageAsync("repo-pkg-remove", "Remove Package", "1.0.0");
        await _repository.ImportPackageAsync(packagePath);
        Assert.True(await _repository.PackageExistsAsync("repo-pkg-remove"));

        // Act
        var result = await _repository.RemovePackageAsync("repo-pkg-remove");

        // Assert
        Assert.True(result.Success);
        Assert.False(await _repository.PackageExistsAsync("repo-pkg-remove"));
    }

    [Fact]
    public async Task RemovePackage_NonexistentPackage_Fails()
    {
        // Act
        var result = await _repository.RemovePackageAsync("nonexistent");

        // Assert
        Assert.False(result.Success);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public async Task VerifyPackage_ValidPackage_ReturnsValid()
    {
        // Arrange
        var packagePath = await CreateTestPackageAsync("repo-pkg-verify", "Verify Package", "1.0.0");
        await _repository.ImportPackageAsync(packagePath);

        // Act
        var result = await _repository.VerifyPackageAsync("repo-pkg-verify");

        // Assert
        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task RefreshAsync_NewPackageOnDisk_AddsToIndex()
    {
        // Arrange - place package in the repository's packages directory
        var packagesDir = Path.Combine(_tempDir, "Packages");
        Directory.CreateDirectory(packagesDir);
        var packagePath = await CreateTestPackageAsync("repo-pkg-refresh", "Refresh Package", "1.0.0");
        // Copy to packages directory
        var destPath = Path.Combine(packagesDir, Path.GetFileName(packagePath));
        File.Copy(packagePath, destPath, true);

        // Act
        var result = await _repository.RefreshAsync();

        // Assert
        Assert.True(result.PackagesAdded > 0);
        Assert.True(await _repository.PackageExistsAsync("repo-pkg-refresh"));
    }

    [Fact]
    public async Task ListPackageFiles_ImportedPackage_ReturnsFiles()
    {
        // Arrange
        var packagePath = await CreateTestPackageAsync("repo-pkg-files", "Files Package", "1.0.0");
        await _repository.ImportPackageAsync(packagePath);

        // Act
        var files = await _repository.ListPackageFilesAsync("repo-pkg-files");

        // Assert
        Assert.NotEmpty(files);
    }

    private async Task<string> CreateTestPackageAsync(string packageId, string name, string version)
    {
        var manifest = new PatchManifest(
            Id: packageId,
            Name: name,
            Version: version,
            Category: PatchCategory.Customization,
            Description: "Test",
            Author: "Test",
            SourceUrl: null,
            TargetAppId: "test-app",
            TargetAppName: "Test App",
            MinTargetVersion: "1.0.0",
            MaxTargetVersion: "2.0.0",
            Dependencies: [],
            Conflicts: [],
            Files: [],
            Hooks: [],
            ConfigSchema: null,
            ManifestHash: "",
            CreatedAt: DateTime.UtcNow,
            License: "MIT");

        var hash = ComputeHash("test");
        var metadata = new PackageMetadata(
            PackageId: packageId,
            Name: name,
            Version: version,
            Description: "Test",
            Author: "Test",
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
            PayloadFiles: ["resources/test.txt"],
            PayloadHashes: new Dictionary<string, string> { ["resources/test.txt"] = hash });

        var payloadFiles = new Dictionary<string, byte[]>
        {
            ["resources/test.txt"] = System.Text.Encoding.UTF8.GetBytes("test content")
        };

        return await _packageWriter.CreatePackageAsync(manifest, metadata, payloadFiles, _tempDir);
    }

    private static string ComputeHash(string content)
    {
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        try
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch { }
    }
}
