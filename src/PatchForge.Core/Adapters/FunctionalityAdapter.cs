using PatchForge.Core.Models;

namespace PatchForge.Core.Adapters;

/// <summary>
/// Applies function hooks through the native hooking bridge. The bridge is not shipped yet,
/// so hook patches are refused rather than reported as applied.
/// </summary>
public class FunctionalityAdapter : PatchAdapterBase
{
    public const string NativeBridgeUnavailableMessage =
        "Functionality patches need the native hooking bridge, which is not included in this version of PATCHFORGE.";

    public override string AdapterId => "functionality";
    public override PatchCategory Category => PatchCategory.FunctionalityExtension;

    public override Task<AdapterResult> ApplyAsync(PatchManifest manifest, InstalledApp targetApp, string installPath)
    {
        if (manifest.Hooks == null || manifest.Hooks.Length == 0)
            return Task.FromResult(new AdapterResult(false, [], [], "No hooks defined in manifest"));

        var hooks = manifest.Hooks.Select(h => $"{h.TargetModule}!{h.TargetFunction}").ToArray();
        return Task.FromResult(new AdapterResult(false, [], hooks, NativeBridgeUnavailableMessage));
    }

    public override Task<AdapterResult> RollbackAsync(string patchId, InstalledApp targetApp) =>
        Task.FromResult(new AdapterResult(true, [], [], "No hooks were applied, so there is nothing to remove."));

    public override Task<bool> ValidateAsync(PatchManifest manifest, InstalledApp targetApp) =>
        Task.FromResult(manifest.Hooks is { Length: > 0 } &&
                        manifest.Hooks.All(h => !string.IsNullOrEmpty(h.TargetModule) && !string.IsNullOrEmpty(h.TargetFunction)));
}
