using PatchForge.Core.Adapters;
using PatchForge.Core.Models;

namespace PatchForge.Tests;

public class FunctionalityAdapterTests
{
    [Fact]
    public async Task ApplyAsync_WithHooks_FailsInsteadOfReportingFakeSuccess()
    {
        var manifest = new PatchManifest(
            Id: "hook-patch", Name: "Hook Patch", Version: "1.0.0",
            Category: PatchCategory.FunctionalityExtension, Description: "Test", Author: "Test",
            SourceUrl: null, TargetAppId: "app", TargetAppName: "App",
            MinTargetVersion: "1.0.0", MaxTargetVersion: "2.0.0",
            Dependencies: [], Conflicts: [], Files: [],
            Hooks: [new PatchHook("user32.dll", "MessageBoxW", HookType.Inline, [0x90], null)],
            ConfigSchema: null!, ManifestHash: "hash", CreatedAt: DateTime.UtcNow, License: "MIT");
        var app = new InstalledApp("app", "App", "1.5.0", "Pub", @"C:\App", @"C:\App\app.exe", false);

        var result = await new FunctionalityAdapter().ApplyAsync(manifest, app, app.InstallPath);

        Assert.False(result.Success);
        Assert.Empty(result.AppliedChanges);
        Assert.Contains("native", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }
}
