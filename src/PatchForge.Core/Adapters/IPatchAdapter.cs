using PatchForge.Core.Models;

namespace PatchForge.Core.Adapters;

public interface IPatchAdapter
{
    string AdapterId { get; }
    PatchCategory Category { get; }
    Task<AdapterResult> ApplyAsync(PatchManifest manifest, InstalledApp targetApp, string installPath);
    Task<AdapterResult> RollbackAsync(string patchId, InstalledApp targetApp);
    Task<bool> ValidateAsync(PatchManifest manifest, InstalledApp targetApp);
}

public record AdapterResult(
    bool Success,
    string[] AppliedChanges,
    string[] FailedChanges,
    string? ErrorMessage);

public abstract class PatchAdapterBase : IPatchAdapter
{
    public abstract string AdapterId { get; }
    public abstract PatchCategory Category { get; }

    public virtual async Task<AdapterResult> ApplyAsync(PatchManifest manifest, InstalledApp targetApp, string installPath)
    {
        await Task.CompletedTask;
        return new AdapterResult(false, [], [], "Not implemented");
    }

    public virtual async Task<AdapterResult> RollbackAsync(string patchId, InstalledApp targetApp)
    {
        await Task.CompletedTask;
        return new AdapterResult(false, [], [], "Not implemented");
    }

    public virtual async Task<bool> ValidateAsync(PatchManifest manifest, InstalledApp targetApp)
    {
        await Task.CompletedTask;
        return true;
    }
}