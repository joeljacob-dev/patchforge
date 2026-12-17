using System.Text.Json;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.Tests;

public class ManifestValidatorTests
{
    private readonly ManifestValidator _validator = new();

    [Fact]
    public async Task ValidateAsync_ValidManifest_ReturnsValid()
    {
        var manifest = CreateValidManifest();
        var json = JsonSerializer.Serialize(manifest);

        var result = await _validator.ValidateAsync(json);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Manifest);
        Assert.Equal(manifest.Id, result.Manifest!.Id);
    }

    [Fact]
    public async Task ValidateAsync_InvalidJson_ReturnsInvalid()
    {
        var result = await _validator.ValidateAsync("{ invalid json }");

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Invalid JSON"));
    }

    [Fact]
    public async Task ValidateAsync_MissingRequiredFields_ReturnsInvalid()
    {
        var manifest = new PatchManifest(
            Id: "",
            Name: "Test",
            Version: "1.0.0",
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
            ManifestHash: "hash",
            CreatedAt: DateTime.UtcNow,
            License: "MIT");

        var json = JsonSerializer.Serialize(manifest);
        var result = await _validator.ValidateAsync(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Id"));
    }

    [Fact]
    public void ComputeManifestHash_ProducesConsistentHash()
    {
        var manifest = CreateValidManifest();
        var hash1 = _validator.ComputeManifestHash(manifest);
        var hash2 = _validator.ComputeManifestHash(manifest);

        Assert.Equal(hash1, hash2);
        Assert.Equal(64, hash1.Length); // SHA-256 hex = 64 chars
    }

    [Fact]
    public async Task ValidateAsync_HashMismatch_ReturnsInvalid()
    {
        var manifest = CreateValidManifest();
        var tamperedManifest = manifest with { ManifestHash = "wrong_hash" };
        var json = JsonSerializer.Serialize(tamperedManifest);

        var result = await _validator.ValidateAsync(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("hash mismatch"));
    }

    private PatchManifest CreateValidManifest()
    {
        var manifest = new PatchManifest(
            Id: "test-patch-001",
            Name: "Test Patch",
            Version: "1.0.0",
            Category: PatchCategory.Customization,
            Description: "A test patch",
            Author: "Tester",
            SourceUrl: "https://example.com",
            TargetAppId: "test-app",
            TargetAppName: "Test Application",
            MinTargetVersion: "1.0.0",
            MaxTargetVersion: "2.0.0",
            Dependencies: [],
            Conflicts: [],
            Files:
            [
                new PatchFile(
                    RelativePath: "resources/theme.dll",
                    ExpectedHash: "abc123",
                    AnchorPattern: null,
                    AnchorOffset: 0,
                    PatchData: [0x01, 0x02, 0x03],
                    Operation: PatchOperation.Replace)
            ],
            Hooks: [],
            ConfigSchema: null,
            ManifestHash: "", // Will be computed
            CreatedAt: DateTime.UtcNow,
            License: "MIT");

        // Compute correct hash
        var correctHash = _validator.ComputeManifestHash(manifest);
        return manifest with { ManifestHash = correctHash };
    }
}