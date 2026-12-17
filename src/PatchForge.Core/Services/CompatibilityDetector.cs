using PatchForge.Core.Models;

namespace PatchForge.Core.Services;

public interface ICompatibilityDetector
{
    Task<CompatibilityResult> CheckCompatibilityAsync(InstalledApp app, PatchManifest manifest);
}

public class CompatibilityDetector : ICompatibilityDetector
{
    public Task<CompatibilityResult> CheckCompatibilityAsync(InstalledApp app, PatchManifest manifest)
    {
        if (!string.Equals(app.Id, manifest.TargetAppId, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(app.Name, manifest.TargetAppName, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new CompatibilityResult(
                CompatibilityStatus.Incompatible,
                $"Target app mismatch: manifest targets {manifest.TargetAppName} ({manifest.TargetAppId}), found {app.Name} ({app.Id})",
                app.Version,
                $"{manifest.MinTargetVersion} - {manifest.MaxTargetVersion}"));
        }

        var currentVersion = ParseVersion(app.Version);
        var minVersion = ParseVersion(manifest.MinTargetVersion);
        var maxVersion = ParseVersion(manifest.MaxTargetVersion);

        if (currentVersion == null || minVersion == null || maxVersion == null)
        {
            return Task.FromResult(new CompatibilityResult(
                CompatibilityStatus.Unknown,
                "Unable to parse version numbers",
                app.Version,
                $"{manifest.MinTargetVersion} - {manifest.MaxTargetVersion}"));
        }

        if (currentVersion < minVersion)
        {
            return Task.FromResult(new CompatibilityResult(
                CompatibilityStatus.Incompatible,
                $"App version {currentVersion} is below minimum required {minVersion}",
                currentVersion.ToString(),
                $"{minVersion} - {maxVersion}"));
        }

        if (currentVersion > maxVersion)
        {
            return Task.FromResult(new CompatibilityResult(
                CompatibilityStatus.Experimental,
                $"App version {currentVersion} exceeds tested maximum {maxVersion} - may be unstable",
                currentVersion.ToString(),
                $"{minVersion} - {maxVersion}"));
        }

        return Task.FromResult(new CompatibilityResult(
            CompatibilityStatus.Compatible,
            "Compatible",
            currentVersion.ToString(),
            $"{minVersion} - {maxVersion}"));
    }

    private Version? ParseVersion(string version)
    {
        if (string.IsNullOrWhiteSpace(version) || version.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            return Version.Parse(version);
        }
        catch
        {
            var parts = version.Split('.', '-', '+');
            if (parts.Length >= 2 && int.TryParse(parts[0], out var major) && int.TryParse(parts[1], out var minor))
            {
                var build = parts.Length > 2 && int.TryParse(parts[2], out var b) ? b : 0;
                var revision = parts.Length > 3 && int.TryParse(parts[3], out var r) ? r : 0;
                return new Version(major, minor, build, revision);
            }
            return null;
        }
    }
}