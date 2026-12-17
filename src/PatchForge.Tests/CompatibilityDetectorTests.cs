using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.Tests;

public class CompatibilityDetectorTests
{
    private readonly CompatibilityDetector _detector = new();

    [Fact]
    public async Task CheckCompatibilityAsync_ExactMatch_ReturnsCompatible()
    {
        var app = new InstalledApp("app1", "Test App", "1.5.0", "Publisher", @"C:\App", @"C:\App\app.exe", false);
        var manifest = CreateManifest("1.0.0", "2.0.0");

        var result = await _detector.CheckCompatibilityAsync(app, manifest);

        Assert.Equal(CompatibilityStatus.Compatible, result.Status);
    }

    [Fact]
    public async Task CheckCompatibilityAsync_BelowMinVersion_ReturnsIncompatible()
    {
        var app = new InstalledApp("app1", "Test App", "0.9.0", "Publisher", @"C:\App", @"C:\App\app.exe", false);
        var manifest = CreateManifest("1.0.0", "2.0.0");

        var result = await _detector.CheckCompatibilityAsync(app, manifest);

        Assert.Equal(CompatibilityStatus.Incompatible, result.Status);
        Assert.Contains("below minimum", result.Reason);
    }

    [Fact]
    public async Task CheckCompatibilityAsync_AboveMaxVersion_ReturnsExperimental()
    {
        var app = new InstalledApp("app1", "Test App", "2.5.0", "Publisher", @"C:\App", @"C:\App\app.exe", false);
        var manifest = CreateManifest("1.0.0", "2.0.0");

        var result = await _detector.CheckCompatibilityAsync(app, manifest);

        Assert.Equal(CompatibilityStatus.Experimental, result.Status);
        Assert.Contains("exceeds tested maximum", result.Reason);
    }

    [Fact]
    public async Task CheckCompatibilityAsync_WrongAppId_ReturnsIncompatible()
    {
        var app = new InstalledApp("different-app", "Different App", "1.5.0", "Publisher", @"C:\App", @"C:\App\app.exe", false);
        var manifest = CreateManifest("1.0.0", "2.0.0", targetAppId: "correct-app");

        var result = await _detector.CheckCompatibilityAsync(app, manifest);

        Assert.Equal(CompatibilityStatus.Incompatible, result.Status);
        Assert.Contains("Target app mismatch", result.Reason);
    }

    [Fact]
    public async Task CheckCompatibilityAsync_UnknownVersion_ReturnsUnknown()
    {
        var app = new InstalledApp("app1", "Test App", "Unknown", "Publisher", @"C:\App", @"C:\App\app.exe", false);
        var manifest = CreateManifest("1.0.0", "2.0.0");

        var result = await _detector.CheckCompatibilityAsync(app, manifest);

        Assert.Equal(CompatibilityStatus.Unknown, result.Status);
    }

    private PatchManifest CreateManifest(string minVer, string maxVer, string targetAppId = "app1")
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