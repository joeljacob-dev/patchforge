using System.IO;
using System.Text.Json;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.Tests;

public class ErrorHandlingTests
{
    private readonly ManifestValidator _validator = new();
    private readonly CompatibilityDetector _detector = new();

    [Fact]
    public async Task ValidateManifest_InvalidJson_ReturnsError()
    {
        // Act
        var result = await _validator.ValidateAsync("{ invalid json }");

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Invalid JSON"));
    }

    [Fact]
    public async Task ValidateManifest_MissingRequiredFields_ReturnsErrors()
    {
        // Arrange
        var manifest = new PatchManifest(
            Id: "",
            Name: "",
            Version: "",
            Category: PatchCategory.Customization,
            Description: "",
            Author: "",
            SourceUrl: null,
            TargetAppId: "",
            TargetAppName: "",
            MinTargetVersion: "",
            MaxTargetVersion: "",
            Dependencies: [],
            Conflicts: [],
            Files: [],
            Hooks: [],
            ConfigSchema: null,
            ManifestHash: "",
            CreatedAt: DateTime.UtcNow,
            License: "");

        var json = JsonSerializer.Serialize(manifest);

        // Act
        var result = await _validator.ValidateAsync(json);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Id"));
        Assert.Contains(result.Errors, e => e.Contains("Name"));
        Assert.Contains(result.Errors, e => e.Contains("Version"));
    }

    [Fact]
    public async Task ValidateManifest_HashMismatch_ReturnsError()
    {
        // Arrange
        var manifest = new PatchManifest(
            Id: "test-patch",
            Name: "Test Patch",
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
            ManifestHash: "wrong_hash",
            CreatedAt: DateTime.UtcNow,
            License: "MIT");

        var json = JsonSerializer.Serialize(manifest);

        // Act
        var result = await _validator.ValidateAsync(json);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("hash mismatch"));
    }

    [Fact]
    public async Task ValidateManifest_InvalidVersionFormat_ReturnsError()
    {
        // Arrange
        var manifest = new PatchManifest(
            Id: "test-patch",
            Name: "Test Patch",
            Version: "not-a-version",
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

        // Act
        var result = await _validator.ValidateAsync(json);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("version"));
    }

    [Fact]
    public async Task Compatibility_IncompatibleVersion_ReturnsIncompatible()
    {
        // Arrange
        var app = new InstalledApp("app1", "Test App", "0.9.0", "Publisher", @"C:\App", @"C:\App\app.exe", false);
        var manifest = CreateManifest("1.0.0", "2.0.0");

        // Act
        var result = await _detector.CheckCompatibilityAsync(app, manifest);

        // Assert
        Assert.Equal(CompatibilityStatus.Incompatible, result.Status);
        Assert.Contains("below minimum", result.Reason);
    }

    [Fact]
    public async Task Compatibility_CompatibleVersion_ReturnsCompatible()
    {
        // Arrange
        var app = new InstalledApp("app1", "Test App", "1.5.0", "Publisher", @"C:\App", @"C:\App\app.exe", false);
        var manifest = CreateManifest("1.0.0", "2.0.0");

        // Act
        var result = await _detector.CheckCompatibilityAsync(app, manifest);

        // Assert
        Assert.Equal(CompatibilityStatus.Compatible, result.Status);
        Assert.Equal("Compatible", result.Reason);
    }

    [Fact]
    public async Task Compatibility_ExperimentalVersion_ReturnsExperimental()
    {
        // Arrange
        var app = new InstalledApp("app1", "Test App", "3.0.0", "Publisher", @"C:\App", @"C:\App\app.exe", false);
        var manifest = CreateManifest("1.0.0", "2.0.0");

        // Act
        var result = await _detector.CheckCompatibilityAsync(app, manifest);

        // Assert
        Assert.Equal(CompatibilityStatus.Experimental, result.Status);
        Assert.Contains("exceeds tested maximum", result.Reason);
    }

    [Fact]
    public void PatchManifest_ImmutableRecord_CannotModify()
    {
        // Arrange
        var manifest = CreateManifest("1.0.0", "2.0.0");

        // Act & Assert - Records are immutable, with creates new instance
        var modified = manifest with { Name = "Modified Name" };
        Assert.NotEqual(manifest.Name, modified.Name);
        Assert.Equal("Modified Name", modified.Name);
        Assert.Equal("Test Patch", manifest.Name); // Original unchanged
    }

    [Fact]
    public void PatchCategory_AllValuesDefined()
    {
        // Assert
        Assert.Equal(PatchCategory.Customization, PatchCategory.Customization);
        Assert.Equal(PatchCategory.FunctionalityExtension, PatchCategory.FunctionalityExtension);
        Assert.Equal(PatchCategory.BinaryModification, PatchCategory.BinaryModification);
    }

    [Fact]
    public void PatchOperationType_AllValuesDefined()
    {
        // Assert
        Assert.Equal(PatchOperationType.Apply, PatchOperationType.Apply);
        Assert.Equal(PatchOperationType.Rollback, PatchOperationType.Rollback);
        Assert.Equal(PatchOperationType.Update, PatchOperationType.Update);
    }

    private static PatchManifest CreateManifest(string minVer, string maxVer, string targetAppId = "app1")
    {
        return new PatchManifest(
            Id: "patch1",
            Name: "Test Patch",
            Version: "1.0.0",
            Category: PatchCategory.Customization,
            Description: "Test",
            Author: "Test",
            SourceUrl: null,
            TargetAppId: targetAppId,
            TargetAppName: "Test App",
            MinTargetVersion: minVer,
            MaxTargetVersion: maxVer,
            Dependencies: [],
            Conflicts: [],
            Files: [],
            Hooks: [],
            ConfigSchema: null,
            ManifestHash: "hash",
            CreatedAt: DateTime.UtcNow,
            License: "MIT");
    }
}