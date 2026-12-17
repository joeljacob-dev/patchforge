using System.Text.Json;

namespace PatchForge.Core.Packaging;

public enum DependencyResolutionStatus
{
    Resolved,
    MissingDependency,
    CircularDependency,
    ConflictDetected,
    UnsatisfiableVersion,
    Unknown
}

public record DependencyConstraint(
    string PackageId,
    string MinVersion,
    string MaxVersion,
    bool IsExclusive);

public record PackageConflict(
    string PackageId1,
    string PackageId2,
    string Reason);

public record DependencyResolutionResult(
    DependencyResolutionStatus Status,
    List<string> ResolvedOrder,
    List<string> MissingDependencies,
    List<PackageConflict> Conflicts,
    List<string> CircularDependencyChain,
    string[] Errors,
    string[] Warnings);

public interface IDependencyResolver
{
    Task<DependencyResolutionResult> ResolveDependenciesAsync(
        string rootPackageId,
        IPatchRepository repository,
        List<string> alreadyInstalled = null);

    Task<DependencyResolutionResult> CheckConflictsAsync(
        List<string> packageIds,
        IPatchRepository repository);

    Task<bool> IsCircularDependencyAsync(
        string packageId,
        List<string> dependencyChain,
        IPatchRepository repository);
}

public class DependencyResolver : IDependencyResolver
{
    public async Task<DependencyResolutionResult> ResolveDependenciesAsync(
        string rootPackageId,
        IPatchRepository repository,
        List<string> alreadyInstalled = null)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var missingDependencies = new List<string>();
        var circularChain = new List<string>();
        var resolvedOrder = new List<string>();
        var visited = new HashSet<string>();
        var visiting = new HashSet<string>();

        alreadyInstalled ??= [];

        // Check if root package exists
        var rootMetadata = await repository.GetPackageMetadataAsync(rootPackageId);
        if (rootMetadata == null)
        {
            errors.Add($"Root package not found: {rootPackageId}");
            return new DependencyResolutionResult(
                DependencyResolutionStatus.Unknown,
                resolvedOrder,
                missingDependencies,
                [],
                circularChain,
                errors.ToArray(),
                warnings.ToArray());
        }

        // Topological sort with cycle detection
        var success = ResolveRecursive(
            rootPackageId,
            repository,
            alreadyInstalled,
            visited,
            visiting,
            resolvedOrder,
            missingDependencies,
            circularChain,
            errors,
            warnings);

        if (!success && circularChain.Count > 0)
        {
            return new DependencyResolutionResult(
                DependencyResolutionStatus.CircularDependency,
                resolvedOrder,
                missingDependencies,
                [],
                circularChain,
                errors.ToArray(),
                warnings.ToArray());
        }

        if (missingDependencies.Count > 0)
        {
            return new DependencyResolutionResult(
                DependencyResolutionStatus.MissingDependency,
                resolvedOrder,
                missingDependencies,
                [],
                circularChain,
                errors.ToArray(),
                warnings.ToArray());
        }

        // Check for conflicts
        var conflictCheck = await CheckConflictsAsync(resolvedOrder, repository);
        if (conflictCheck.Conflicts.Count > 0)
        {
            return new DependencyResolutionResult(
                DependencyResolutionStatus.ConflictDetected,
                resolvedOrder,
                missingDependencies,
                conflictCheck.Conflicts,
                circularChain,
                errors.ToArray(),
                warnings.ToArray());
        }

        return new DependencyResolutionResult(
            DependencyResolutionStatus.Resolved,
            resolvedOrder,
            missingDependencies,
            [],
            circularChain,
            errors.ToArray(),
            warnings.ToArray());
    }

    private bool ResolveRecursive(
        string packageId,
        IPatchRepository repository,
        List<string> alreadyInstalled,
        HashSet<string> visited,
        HashSet<string> visiting,
        List<string> resolvedOrder,
        List<string> missingDependencies,
        List<string> circularChain,
        List<string> errors,
        List<string> warnings)
    {
        if (alreadyInstalled.Contains(packageId))
        {
            resolvedOrder.Add(packageId);
            return true;
        }

        if (visited.Contains(packageId))
            return true;

        if (visiting.Contains(packageId))
        {
            // Circular dependency detected
            circularChain.Add(packageId);
            return false;
        }

        visiting.Add(packageId);

        var metadata = repository.GetPackageMetadataAsync(packageId).Result;
        if (metadata == null)
        {
            missingDependencies.Add(packageId);
            visiting.Remove(packageId);
            return false;
        }

        foreach (var depId in metadata.Dependencies)
        {
            if (!ResolveRecursive(
                depId,
                repository,
                alreadyInstalled,
                visited,
                visiting,
                resolvedOrder,
                missingDependencies,
                circularChain,
                errors,
                warnings))
            {
                if (circularChain.Count > 0 && !circularChain.Contains(packageId))
                    circularChain.Add(packageId);
                visiting.Remove(packageId);
                return false;
            }
        }

        visiting.Remove(packageId);
        visited.Add(packageId);
        resolvedOrder.Add(packageId);
        return true;
    }

    public async Task<DependencyResolutionResult> CheckConflictsAsync(
        List<string> packageIds,
        IPatchRepository repository)
    {
        var conflicts = new List<PackageConflict>();
        var errors = new List<string>();
        var warnings = new List<string>();

        for (int i = 0; i < packageIds.Count; i++)
        {
            var pkg1Meta = await repository.GetPackageMetadataAsync(packageIds[i]);
            if (pkg1Meta == null) continue;

            for (int j = i + 1; j < packageIds.Count; j++)
            {
                var pkg2Meta = await repository.GetPackageMetadataAsync(packageIds[j]);
                if (pkg2Meta == null) continue;

                // Check explicit conflicts
                if (pkg1Meta.Conflicts.Contains(packageIds[j]))
                {
                    conflicts.Add(new PackageConflict(
                        packageIds[i],
                        packageIds[j],
                        $"Package {packageIds[i]} explicitly conflicts with {packageIds[j]}"));
                }

                if (pkg2Meta.Conflicts.Contains(packageIds[i]))
                {
                    conflicts.Add(new PackageConflict(
                        packageIds[j],
                        packageIds[i],
                        $"Package {packageIds[j]} explicitly conflicts with {packageIds[i]}"));
                }

                // Check target app conflicts
                if (!string.Equals(pkg1Meta.TargetAppIds.FirstOrDefault(), pkg2Meta.TargetAppIds.FirstOrDefault(), StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrEmpty(pkg1Meta.TargetAppIds.FirstOrDefault())
                    && !string.IsNullOrEmpty(pkg2Meta.TargetAppIds.FirstOrDefault()))
                {
                    // Different target apps - potential conflict if both modify same files
                    warnings.Add($"Packages target different applications: {packageIds[i]} -> {pkg1Meta.TargetAppNames.FirstOrDefault() ?? "unknown"}, {packageIds[j]} -> {pkg2Meta.TargetAppNames.FirstOrDefault() ?? "unknown"}");
                }
            }
        }

        var status = conflicts.Count > 0
            ? DependencyResolutionStatus.ConflictDetected
            : DependencyResolutionStatus.Resolved;

        return new DependencyResolutionResult(
            status,
            packageIds,
            [],
            conflicts,
            [],
            errors.ToArray(),
            warnings.ToArray());
    }

    public async Task<bool> IsCircularDependencyAsync(
        string packageId,
        List<string> dependencyChain,
        IPatchRepository repository)
    {
        var metadata = await repository.GetPackageMetadataAsync(packageId);
        if (metadata == null) return false;

        foreach (var depId in metadata.Dependencies)
        {
            if (dependencyChain.Contains(depId))
                return true;

            var newChain = new List<string>(dependencyChain) { depId };
            if (await IsCircularDependencyAsync(depId, newChain, repository))
                return true;
        }

        return false;
    }
}
