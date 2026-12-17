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

public class DependencyResolverTests
{
    private readonly string _tempDir;
    private readonly string _dbPath;
    private readonly PatchForgeDbContext _dbContext;
    private readonly IPackageReader _packageReader;
    private readonly IPackageWriter _packageWriter;
    private readonly IPatchRepository _repository;
    private readonly IDependencyResolver _resolver;

    public DependencyResolverTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dep_test_{Guid.NewGuid():N}");
        _dbPath = Path.Combine(Path.GetTempPath(), $"dep_db_{Guid.NewGuid():N}.db");
        Directory.CreateDirectory(_tempDir);

        var options = new DbContextOptionsBuilder<PatchForgeDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _dbContext = new PatchForgeDbContext(options);
        _dbContext.Database.EnsureCreated();

        _packageReader = new ZipPackageReader();
        _packageWriter = new ZipPackageWriter();
        _repository = new LocalPatchRepository(_dbContext, _packageReader, _tempDir);
        _resolver = new DependencyResolver();
    }

    [Fact]
    public async Task ResolveDependencies_NoDependencies_ReturnsResolved()
    {
        // Arrange
        await CreateAndImportPackageAsync("dep-pkg-root", "Root Package", "1.0.0", dependencies: []);

        // Act
        var result = await _resolver.ResolveDependenciesAsync("dep-pkg-root", _repository);

        // Assert
        Assert.Equal(DependencyResolutionStatus.Resolved, result.Status);
        Assert.Contains("dep-pkg-root", result.ResolvedOrder);
        Assert.Empty(result.MissingDependencies);
    }

    [Fact]
    public async Task ResolveDependencies_WithDependencies_ResolvesInOrder()
    {
        // Arrange
        await CreateAndImportPackageAsync("dep-pkg-dep1", "Dependency 1", "1.0.0", dependencies: []);
        await CreateAndImportPackageAsync("dep-pkg-dep2", "Dependency 2", "1.0.0", dependencies: ["dep-pkg-dep1"]);
        await CreateAndImportPackageAsync("dep-pkg-root", "Root Package", "1.0.0", dependencies: ["dep-pkg-dep2"]);

        // Act
        var result = await _resolver.ResolveDependenciesAsync("dep-pkg-root", _repository);

        // Assert
        Assert.Equal(DependencyResolutionStatus.Resolved, result.Status);
        // Dependencies should come before dependents
        var dep1Index = result.ResolvedOrder.IndexOf("dep-pkg-dep1");
        var dep2Index = result.ResolvedOrder.IndexOf("dep-pkg-dep2");
        var rootIndex = result.ResolvedOrder.IndexOf("dep-pkg-root");
        Assert.True(dep1Index < dep2Index);
        Assert.True(dep2Index < rootIndex);
    }

    [Fact]
    public async Task ResolveDependencies_MissingDependency_ReturnsMissing()
    {
        // Arrange
        await CreateAndImportPackageAsync("dep-pkg-root-missing", "Root Missing", "1.0.0", dependencies: ["nonexistent-dep"]);

        // Act
        var result = await _resolver.ResolveDependenciesAsync("dep-pkg-root-missing", _repository);

        // Assert
        Assert.Equal(DependencyResolutionStatus.MissingDependency, result.Status);
        Assert.Contains("nonexistent-dep", result.MissingDependencies);
    }

    [Fact]
    public async Task ResolveDependencies_CircularDependency_ReturnsCircular()
    {
        // Arrange - create packages with circular dependency (A depends on B, B depends on A)
        await CreateAndImportPackageAsync("dep-pkg-circ-a", "Circular A", "1.0.0", dependencies: ["dep-pkg-circ-b"]);
        await CreateAndImportPackageAsync("dep-pkg-circ-b", "Circular B", "1.0.0", dependencies: ["dep-pkg-circ-a"]);

        // Act
        var result = await _resolver.ResolveDependenciesAsync("dep-pkg-circ-a", _repository);

        // Assert
        Assert.Equal(DependencyResolutionStatus.CircularDependency, result.Status);
        Assert.NotEmpty(result.CircularDependencyChain);
    }

    [Fact]
    public async Task CheckConflicts_ExplicitConflict_Detected()
    {
        // Arrange
        await CreateAndImportPackageAsync("dep-pkg-conflict-a", "Conflict A", "1.0.0", conflicts: ["dep-pkg-conflict-b"]);
        await CreateAndImportPackageAsync("dep-pkg-conflict-b", "Conflict B", "1.0.0", conflicts: ["dep-pkg-conflict-a"]);

        // Act
        var result = await _resolver.CheckConflictsAsync(["dep-pkg-conflict-a", "dep-pkg-conflict-b"], _repository);

        // Assert - conflicts detected in both directions
        Assert.Equal(DependencyResolutionStatus.ConflictDetected, result.Status);
        Assert.True(result.Conflicts.Count >= 1);
        Assert.Contains(result.Conflicts, c => c.PackageId1 == "dep-pkg-conflict-a" && c.PackageId2 == "dep-pkg-conflict-b");
    }

    [Fact]
    public async Task CheckConflicts_NoConflict_ReturnsResolved()
    {
        // Arrange
        await CreateAndImportPackageAsync("dep-pkg-no-conflict-a", "No Conflict A", "1.0.0");
        await CreateAndImportPackageAsync("dep-pkg-no-conflict-b", "No Conflict B", "1.0.0");

        // Act
        var result = await _resolver.CheckConflictsAsync(["dep-pkg-no-conflict-a", "dep-pkg-no-conflict-b"], _repository);

        // Assert
        Assert.Equal(DependencyResolutionStatus.Resolved, result.Status);
        Assert.Empty(result.Conflicts);
    }

    [Fact]
    public async Task IsCircularDependency_DirectCircular_ReturnsTrue()
    {
        // Arrange
        await CreateAndImportPackageAsync("dep-pkg-circ-check-a", "Check A", "1.0.0", dependencies: ["dep-pkg-circ-check-b"]);
        await CreateAndImportPackageAsync("dep-pkg-circ-check-b", "Check B", "1.0.0", dependencies: ["dep-pkg-circ-check-a"]);

        // Act
        var result = await _resolver.IsCircularDependencyAsync("dep-pkg-circ-check-a", [], _repository);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task IsCircularDependency_NoCircular_ReturnsFalse()
    {
        // Arrange
        await CreateAndImportPackageAsync("dep-pkg-no-circ-a", "No Circ A", "1.0.0", dependencies: ["dep-pkg-no-circ-b"]);
        await CreateAndImportPackageAsync("dep-pkg-no-circ-b", "No Circ B", "1.0.0", dependencies: []);

        // Act
        var result = await _resolver.IsCircularDependencyAsync("dep-pkg-no-circ-a", [], _repository);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task ResolveDependencies_AlreadyInstalled_DoesNotReResolve()
    {
        // Arrange
        await CreateAndImportPackageAsync("dep-pkg-installed", "Already Installed", "1.0.0", dependencies: []);

        // Act
        var result = await _resolver.ResolveDependenciesAsync("dep-pkg-installed", _repository, alreadyInstalled: ["dep-pkg-installed"]);

        // Assert
        Assert.Equal(DependencyResolutionStatus.Resolved, result.Status);
        Assert.Contains("dep-pkg-installed", result.ResolvedOrder);
    }

    private async Task<string> CreateAndImportPackageAsync(
        string packageId,
        string name,
        string version,
        string[]? dependencies = null,
        string[]? conflicts = null)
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
            Dependencies: dependencies ?? [],
            Conflicts: conflicts ?? [],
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
            Dependencies: dependencies ?? [],
            Conflicts: conflicts ?? [],
            PayloadFiles: [],
            PayloadHashes: new Dictionary<string, string>());

        var packagePath = await _packageWriter.CreatePackageAsync(manifest, metadata, new Dictionary<string, byte[]>(), _tempDir);
        await _repository.ImportPackageAsync(packagePath);
        return packagePath;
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
