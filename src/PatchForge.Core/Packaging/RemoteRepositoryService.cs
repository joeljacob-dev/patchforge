using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.Core.Packaging;

public enum RepositoryTrustLevel
{
    Unknown,
    Official,
    Trusted,
    Untrusted,
    Revoked
}

public enum RepositoryType
{
    GitHub,
    GitLab,
    Generic
}

public record RepositoryPackageInfo(
    string PackageId,
    string Name,
    string Version,
    string Description,
    string Author,
    string License,
    string PackageUrl,
    string PackageHash,
    string SignatureUrl,
    string SignerKeyId,
    string[] Dependencies,
    string[] Conflicts,
    string Category,
    string TargetAppId,
    string TargetAppName,
    string MinTargetVersion,
    string MaxTargetVersion,
    DateTime CreatedAt,
    string[] RequiredPermissions);

public record RepositoryIndex(
    string RepositoryId,
    string Name,
    string Description,
    string Author,
    string Url,
    string IndexVersion,
    List<RepositoryPackageInfo> Packages,
    DateTime LastUpdated);

public record RemoteRepository(
    string Id,
    string Name,
    string Url,
    RepositoryType Type,
    RepositoryTrustLevel TrustLevel,
    bool IsEnabled,
    DateTime? LastIndexed,
    string? LastError,
    string? SignerKeyId,
    int PackageCount);

public interface IRemoteRepositoryClient
{
    Task<RepositoryIndex?> DownloadIndexAsync(string repositoryUrl, string? etag = null);
    Task<byte[]> DownloadPackageAsync(string packageUrl);
}

public interface IRemoteRepositoryService
{
    Task AddRepositoryAsync(string name, string url, RepositoryType type, RepositoryTrustLevel trustLevel);
    Task RemoveRepositoryAsync(string repositoryId);
    Task<List<RemoteRepository>> ListRepositoriesAsync();
    Task<RepositoryRefreshResult> RefreshRepositoryAsync(string repositoryId);
    Task<RepositoryRefreshResult> RefreshAllRepositoriesAsync();
    Task<List<RepositoryPackageInfo>> DiscoverPackagesAsync(string? searchQuery = null);
    Task<RepositoryPackageInfo?> GetPackageInfoAsync(string repositoryId, string packageId);
    Task<byte[]> DownloadPackageAsync(string repositoryId, string packageId);
    Task<bool> IsRepositoryTrustedAsync(string repositoryId);
    Task SetRepositoryTrustAsync(string repositoryId, RepositoryTrustLevel trustLevel);
}

public class RemoteRepositoryService : IRemoteRepositoryService
{
    private readonly PatchForgeDbContext _dbContext;
    private readonly IRemoteRepositoryClient _client;
    private readonly IPatchRepository _localRepository;
    private readonly IPackageSigningService _signingService;
    private readonly IPackageTrustService _trustService;
    private readonly IPackageReader _packageReader;
    private readonly Dictionary<string, RemoteRepository> _repositories = new();

    public RemoteRepositoryService(
        PatchForgeDbContext dbContext,
        IRemoteRepositoryClient client,
        IPatchRepository localRepository,
        IPackageSigningService signingService,
        IPackageTrustService trustService,
        IPackageReader packageReader)
    {
        _dbContext = dbContext;
        _client = client;
        _localRepository = localRepository;
        _signingService = signingService;
        _trustService = trustService;
        _packageReader = packageReader;
    }

    public async Task AddRepositoryAsync(string name, string url, RepositoryType type, RepositoryTrustLevel trustLevel)
    {
        var repositoryId = GenerateRepositoryId(url);

        if (_repositories.ContainsKey(repositoryId))
            throw new InvalidOperationException($"Repository already exists: {repositoryId}");

        var repository = new RemoteRepository(
            repositoryId,
            name,
            url,
            type,
            trustLevel,
            true,
            null,
            null,
            null,
            0);

        _repositories[repositoryId] = repository;

        var entity = new RemoteRepositoryEntity
        {
            RepositoryId = repositoryId,
            Name = name,
            Url = url,
            Type = type.ToString(),
            TrustLevel = trustLevel.ToString(),
            IsEnabled = true,
            PackageCount = 0
        };

        _dbContext.RemoteRepositories.Add(entity);
        await _dbContext.SaveChangesAsync();
    }

    public async Task RemoveRepositoryAsync(string repositoryId)
    {
        if (!_repositories.ContainsKey(repositoryId))
            throw new InvalidOperationException($"Repository not found: {repositoryId}");

        _repositories.Remove(repositoryId);

        var entity = await _dbContext.RemoteRepositories
            .FirstOrDefaultAsync(r => r.RepositoryId == repositoryId);

        if (entity != null)
        {
            _dbContext.RemoteRepositories.Remove(entity);
            await _dbContext.SaveChangesAsync();
        }
    }

    public async Task<List<RemoteRepository>> ListRepositoriesAsync()
    {
        var dbRepos = await _dbContext.RemoteRepositories.ToListAsync();

        foreach (var r in dbRepos)
        {
            if (!_repositories.ContainsKey(r.RepositoryId))
            {
                var repo = new RemoteRepository(
                    r.RepositoryId,
                    r.Name,
                    r.Url,
                    Enum.Parse<RepositoryType>(r.Type),
                    Enum.Parse<RepositoryTrustLevel>(r.TrustLevel),
                    r.IsEnabled,
                    r.LastIndexed,
                    r.LastError,
                    r.SignerKeyId,
                    r.PackageCount);
                _repositories[r.RepositoryId] = repo;
            }
        }

        return _repositories.Values.Where(r => r.IsEnabled).ToList();
    }

    public async Task<RepositoryRefreshResult> RefreshRepositoryAsync(string repositoryId)
    {
        if (!_repositories.TryGetValue(repositoryId, out var repository))
            throw new InvalidOperationException($"Repository not found: {repositoryId}");

        if (!repository.IsEnabled)
            return new RepositoryRefreshResult(0, 0, 0, 0, new[] { "Repository is disabled" });

        var errors = new List<string>();
        int scanned = 0, added = 0, updated = 0, removed = 0;

        try
        {
            var index = await _client.DownloadIndexAsync(repository.Url);
            if (index == null)
            {
            errors.Add($"Failed to download index from {repository.Url}");
            return new RepositoryRefreshResult(0, 0, 0, 0, errors.ToArray());
            }

            scanned = index.Packages.Count;
            var existingPackageIds = await _localRepository.ListPackagesAsync()
                .ContinueWith(t => t.Result.Select(p => p.PackageId).ToHashSet());

            var newPackageIds = new HashSet<string>();

            foreach (var pkgInfo in index.Packages)
            {
                newPackageIds.Add(pkgInfo.PackageId);

                // Verify package signature
                var signatureValid = false;
                if (!string.IsNullOrEmpty(pkgInfo.SignerKeyId) && !string.IsNullOrEmpty(pkgInfo.PackageHash))
                {
                    // Download package to verify signature
                    try
                    {
                        var packageBytes = await _client.DownloadPackageAsync(pkgInfo.PackageUrl);
                        var tempPath = Path.Combine(Path.GetTempPath(), $"{pkgInfo.PackageId}.pfpkg");
                        await File.WriteAllBytesAsync(tempPath, packageBytes);

                        var sigResult = await _packageReader?.VerifyPackageSignatureAsync(tempPath, pkgInfo.SignerKeyId) ??
                            new SignatureVerificationResult(false, string.Empty, "Package reader not available");

                        signatureValid = sigResult.IsValid;
                    }
                    catch
        {
                        // Download or verification failed
                    }
                }

                var trustResult = await _trustService.EvaluatePackageTrustAsync(
                    pkgInfo.PackageId,
                    pkgInfo.SignerKeyId ?? string.Empty,
                    !string.IsNullOrEmpty(pkgInfo.SignatureUrl),
                    signatureValid ? null : "Signature verification failed or not available");

                if (trustResult.TrustLevel == PackageTrustLevel.Revoked)
                {
                    errors.Add($"Package {pkgInfo.PackageId} from revoked publisher");
                    continue;
                }

                if (existingPackageIds.Contains(pkgInfo.PackageId))
                {
                    updated++;
                }
                else
                {
                    added++;
                }
            }

            // Remove packages no longer in index
            removed = existingPackageIds.Count - newPackageIds.Count;

            // Update repository last indexed time
            var entity = await _dbContext.RemoteRepositories
                .FirstOrDefaultAsync(r => r.RepositoryId == repositoryId);
            if (entity != null)
            {
                entity.LastIndexed = DateTime.UtcNow;
                entity.PackageCount = scanned;
                await _dbContext.SaveChangesAsync();
            }
        }
        catch (Exception ex)
        {
            errors.Add(ex.Message);
        }

        return new RepositoryRefreshResult(scanned, added, updated, removed, errors.ToArray());
    }

    public async Task<RepositoryRefreshResult> RefreshAllRepositoriesAsync()
    {
        var totalScanned = 0;
        var totalAdded = 0;
        var totalUpdated = 0;
        var totalRemoved = 0;
        var allErrors = new List<string>();

        var repos = await ListRepositoriesAsync();
        foreach (var repo in repos)
        {
            var result = await RefreshRepositoryAsync(repo.Id);
            totalScanned += result.PackagesScanned;
            totalAdded += result.PackagesAdded;
            totalUpdated += result.PackagesUpdated;
            totalRemoved += result.PackagesRemoved;
            allErrors.AddRange(result.Errors);
        }

        return new RepositoryRefreshResult(totalScanned, totalAdded, totalUpdated, totalRemoved, allErrors.ToArray());
    }

    public async Task<List<RepositoryPackageInfo>> DiscoverPackagesAsync(string? searchQuery = null)
    {
        var repos = await ListRepositoriesAsync();
        var allPackages = new List<RepositoryPackageInfo>();

        foreach (var repo in repos)
        {
            try
            {
                var index = await _client.DownloadIndexAsync(repo.Url);
                if (index != null)
                {
                    foreach (var pkg in index.Packages)
                    {
                        if (string.IsNullOrWhiteSpace(searchQuery) ||
                            pkg.Name.Contains(searchQuery, StringComparison.OrdinalIgnoreCase) ||
                            pkg.PackageId.Contains(searchQuery, StringComparison.OrdinalIgnoreCase) ||
                            pkg.Author.Contains(searchQuery, StringComparison.OrdinalIgnoreCase))
                        {
                            allPackages.Add(pkg);
                        }
                    }
                }
            }
            catch
            {
                // Skip repositories that fail to download
            }
        }

        return allPackages;
    }

    public async Task<RepositoryPackageInfo?> GetPackageInfoAsync(string repositoryId, string packageId)
    {
        if (!_repositories.TryGetValue(repositoryId, out var repository))
            return null;

        try
        {
            var index = await _client.DownloadIndexAsync(repository.Url);
            if (index == null) return null;

            return index.Packages.FirstOrDefault(p => p.PackageId == packageId);
        }
        catch
        {
            return null;
        }
    }

    public async Task<byte[]> DownloadPackageAsync(string repositoryId, string packageId)
    {
        var info = await GetPackageInfoAsync(repositoryId, packageId);
        if (info == null)
            throw new InvalidOperationException($"Package not found: {packageId}");

        return await _client.DownloadPackageAsync(info.PackageUrl);
    }

    public async Task<bool> IsRepositoryTrustedAsync(string repositoryId)
    {
        if (!_repositories.TryGetValue(repositoryId, out var repository))
            return false;

        return repository.TrustLevel != RepositoryTrustLevel.Untrusted &&
               repository.TrustLevel != RepositoryTrustLevel.Revoked;
    }

    public async Task SetRepositoryTrustAsync(string repositoryId, RepositoryTrustLevel trustLevel)
    {
        if (!_repositories.TryGetValue(repositoryId, out var repository))
            throw new InvalidOperationException($"Repository not found: {repositoryId}");

        var updated = repository with { TrustLevel = trustLevel };
        _repositories[repositoryId] = updated;

        var entity = await _dbContext.RemoteRepositories
            .FirstOrDefaultAsync(r => r.RepositoryId == repositoryId);
        if (entity != null)
        {
            entity.TrustLevel = trustLevel.ToString();
            await _dbContext.SaveChangesAsync();
        }
    }

    private static string GenerateRepositoryId(string url)
    {
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(url.TrimEnd('/').ToLowerInvariant()));
        return Convert.ToHexString(hash).Substring(0, 16);
    }
}
