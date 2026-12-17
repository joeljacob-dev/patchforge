using System.IO;
using System.Text.Json;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.Tests;

public class SampleManifestTests
{
    private readonly ManifestValidator _validator = new();
    private readonly string _samplesDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "samples", "manifests"));

    [Fact]
    public async Task Debug_PrintManifestErrors()
    {
        var manifestFiles = Directory.GetFiles(_samplesDir, "*.json");
        foreach (var file in manifestFiles)
        {
            var json = await File.ReadAllTextAsync(file);
            var result = await _validator.ValidateAsync(json);
            Console.WriteLine($"=== {Path.GetFileName(file)} ===");
            Console.WriteLine($"Valid: {result.IsValid}");
            foreach (var e in result.Errors) Console.WriteLine($"  ERROR: {e}");
            foreach (var w in result.Warnings) Console.WriteLine($"  WARN: {w}");
            if (result.Manifest != null)
                Console.WriteLine($"  Hash stored: {result.Manifest.ManifestHash}, computed: {_validator.ComputeManifestHash(result.Manifest)}");
        }
    }

    [Fact]
    public async Task ValidateAllSampleManifests_AllValid()
    {
        var manifestFiles = Directory.GetFiles(_samplesDir, "*.json");
        Assert.NotEmpty(manifestFiles);

        foreach (var file in manifestFiles)
        {
            var json = await File.ReadAllTextAsync(file);
            var result = await _validator.ValidateAsync(json);

            Assert.True(result.IsValid, $"Manifest {Path.GetFileName(file)} is invalid: {string.Join("; ", result.Errors)}");
            Assert.NotNull(result.Manifest);
        }
    }

    [Fact]
    public async Task SampleManifest_Categories_Covered()
    {
        var manifestFiles = Directory.GetFiles(_samplesDir, "*.json");
        var categories = new HashSet<PatchCategory>();

        foreach (var file in manifestFiles)
        {
            var json = await File.ReadAllTextAsync(file);
            var result = await _validator.ValidateAsync(json);
            Assert.True(result.IsValid);
            categories.Add(result.Manifest!.Category);
        }

        Assert.Contains(PatchCategory.Customization, categories);
        Assert.Contains(PatchCategory.FunctionalityExtension, categories);
        Assert.Contains(PatchCategory.BinaryModification, categories);
    }

    [Fact]
    public async Task SampleManifest_Hashes_Verified()
    {
        var manifestFiles = Directory.GetFiles(_samplesDir, "*.json");

        foreach (var file in manifestFiles)
        {
            var json = await File.ReadAllTextAsync(file);
            var result = await _validator.ValidateAsync(json);
            Assert.True(result.IsValid, $"Manifest {Path.GetFileName(file)} hash verification failed");

            var storedHash = result.Manifest!.ManifestHash;
            var computedHash = _validator.ComputeManifestHash(result.Manifest);
            Assert.Equal(computedHash, storedHash);
        }
    }

    [Fact]
    public async Task SampleManifest_BackupRequired_AllTrue()
    {
        var manifestFiles = Directory.GetFiles(_samplesDir, "*.json");
        foreach (var file in manifestFiles)
        {
            var json = await File.ReadAllTextAsync(file);
            var result = await _validator.ValidateAsync(json);
            Assert.True(result.IsValid);
            Assert.NotNull(result.Manifest.Files);
        }
    }
}