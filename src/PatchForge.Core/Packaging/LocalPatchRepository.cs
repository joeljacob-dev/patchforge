using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.Core.Packaging;

public interface IPatchRepository
{
    Task<RepositoryImportResult> ImportPackageAsync(string packagePath);
    Task<PackageMetadata?> GetPackageMetadataAsync(string packageId);
    Task<PatchManifest?> GetPackageManifestAsync(string packageId);
    Task<List<PackageMetadata>> ListPackagesAsync();
    Task<List<PackageMetadata>> SearchPackagesAsync(string query);
    Task<bool> PackageExistsAsync(string packageId);
    Task<RepositoryRemovalResult> RemovePackageAsync(string packageId);
    Task<RepositoryRefreshResult> RefreshAsync();
    Task<PackageValidationResult> VerifyPackageAsync(string packageId);
    Task<SignatureVerificationResult> VerifyPackageSignatureAsync(string packageId, string publicKeyBase64);
    Task<Stream> GetPayloadFileAsync(string packageId, string payloadPath);
    Task<List<PackageEntry>> ListPackageFilesAsync(string packageId);
}

public record RepositoryImportResult(
    bool Success,
    string PackageId,
    string PackagePath,
    string[] Errors,
    string[] Warnings);

public record RepositoryRemovalResult(
    bool Success,
    string PackageId,
    string[] Errors);

public record RepositoryRefreshResult(
    int PackagesScanned,
    int PackagesAdded,
    int PackagesUpdated,
    int PackagesRemoved,
    string[] Errors);

public record PackageIndexEntry(
    string PackageId,
    string Name,
    string Version,
    string Category,
    string TargetAppId,
    string TargetAppName,
    string MinTargetVersion,
    string MaxTargetVersion,
    string Author,
    string License,
    string PackagePath,
    string PackageHash,
    DateTime IndexedAt,
    bool IsValid);

public class LocalPatchRepository : IPatchRepository
{
    private readonly PatchForgeDbContext _dbContext;
    private readonly IPackageReader _packageReader;
    private readonly string _repositoryRoot;
    private readonly string _packagesDirectory;

    public LocalPatchRepository(PatchForgeDbContext dbContext, IPackageReader packageReader, string? repositoryRoot = null)
    {
        _dbContext = dbContext;
        _packageReader = packageReader;
        _repositoryRoot = repositoryRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PatchForge",
            "Repository");
        _packagesDirectory = Path.Combine(_repositoryRoot, "Packages");
        Directory.CreateDirectory(_packagesDirectory);
    }

    public async Task<RepositoryImportResult> ImportPackageAsync(string packagePath)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (!File.Exists(packagePath))
        {
            errors.Add($"Package file not found: {packagePath}");
            return new RepositoryImportResult(false, string.Empty, string.Empty, errors.ToArray(), warnings.ToArray());
        }

        // Validate the package first
        var validation = await _packageReader.ValidateAsync(packagePath);
        if (!validation.IsValid)
        {
            errors.AddRange(validation.Errors);
            return new RepositoryImportResult(false, string.Empty, string.Empty, errors.ToArray(), validation.Warnings.ToArray());
        }

        warnings.AddRange(validation.Warnings);

        try
        {
            // Read metadata to get package ID
            var metadata = await _packageReader.ReadMetadataAsync(packagePath);
            var packageId = metadata.PackageId;

            // Check for duplicate
            if (await PackageExistsAsync(packageId))
            {
                errors.Add($"Package already exists: {packageId}");
                return new RepositoryImportResult(false, packageId, string.Empty, errors.ToArray(), warnings.ToArray());
            }

            // Compute package hash
            var packageHash = await ComputeFileHashAsync(packagePath);

            // Copy package to repository
            var destinationPath = Path.Combine(_packagesDirectory, $"{packageId}_{metadata.Version}.pfpkg");
            if (File.Exists(destinationPath))
                File.Delete(destinationPath);

            File.Copy(packagePath, destinationPath, true);

            // Index in database
            var indexEntry = new PackageIndexEntity
            {
                PackageId = packageId,
                Name = metadata.Name,
                Version = metadata.Version,
                Category = metadata.Category.ToString(),
                TargetAppId = metadata.TargetAppIds.FirstOrDefault() ?? string.Empty,
                TargetAppName = metadata.TargetAppNames.FirstOrDefault() ?? string.Empty,
                MinTargetVersion = metadata.MinTargetVersion,
                MaxTargetVersion = metadata.MaxTargetVersion,
                Author = metadata.Author,
                License = metadata.License,
                PackagePath = destinationPath,
                PackageHash = packageHash,
                IndexedAt = DateTime.UtcNow,
                IsValid = true
            };

            _dbContext.PackageIndexes.Add(indexEntry);
            await _dbContext.SaveChangesAsync();

            return new RepositoryImportResult(true, packageId, destinationPath, errors.ToArray(), warnings.ToArray());
        }
        catch (Exception ex)
        {
            errors.Add($"Import failed: {ex.Message}");
            return new RepositoryImportResult(false, string.Empty, string.Empty, errors.ToArray(), warnings.ToArray());
        }
    }

    public async Task<PackageMetadata?> GetPackageMetadataAsync(string packageId)
    {
        var entry = await _dbContext.PackageIndexes
            .FirstOrDefaultAsync(p => p.PackageId == packageId);

        if (entry == null || !File.Exists(entry.PackagePath))
            return null;

        try
        {
            return await _packageReader.ReadMetadataAsync(entry.PackagePath);
        }
        catch
        {
            return null;
        }
    }

    public async Task<PatchManifest?> GetPackageManifestAsync(string packageId)
    {
        var entry = await _dbContext.PackageIndexes
            .FirstOrDefaultAsync(p => p.PackageId == packageId);

        if (entry == null || !File.Exists(entry.PackagePath))
            return null;

        try
        {
            return await _packageReader.ReadManifestAsync(entry.PackagePath);
        }
        catch
        {
            return null;
        }
    }

    public async Task<List<PackageMetadata>> ListPackagesAsync()
    {
        var entries = await _dbContext.PackageIndexes
            .Where(p => p.IsValid)
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Version)
            .ToListAsync();

        var results = new List<PackageMetadata>();
        foreach (var entry in entries)
        {
            try
            {
                var metadata = await _packageReader.ReadMetadataAsync(entry.PackagePath);
                if (metadata != null)
                    results.Add(metadata);
            }
            catch
            {
                // Skip packages that can't be read
            }
        }
        return results;
    }

    public async Task<List<PackageMetadata>> SearchPackagesAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return await ListPackagesAsync();

        var lowerQuery = query.ToLowerInvariant();
        var entries = await _dbContext.PackageIndexes
            .Where(p => p.IsValid &&
                (p.Name.ToLower().Contains(lowerQuery) ||
                 p.PackageId.ToLower().Contains(lowerQuery) ||
                 p.Author.ToLower().Contains(lowerQuery) ||
                 p.TargetAppName.ToLower().Contains(lowerQuery)))
            .OrderBy(p => p.Name)
            .ToListAsync();

        var results = new List<PackageMetadata>();
        foreach (var entry in entries)
        {
            try
            {
                var metadata = await _packageReader.ReadMetadataAsync(entry.PackagePath);
                if (metadata != null)
                    results.Add(metadata);
            }
            catch
            {
                // Skip packages that can't be read
            }
        }
        return results;
    }

    public async Task<bool> PackageExistsAsync(string packageId)
    {
        return await _dbContext.PackageIndexes
            .AnyAsync(p => p.PackageId == packageId);
    }

    public async Task<RepositoryRemovalResult> RemovePackageAsync(string packageId)
    {
        var errors = new List<string>();

        var entry = await _dbContext.PackageIndexes
            .FirstOrDefaultAsync(p => p.PackageId == packageId);

        if (entry == null)
        {
            errors.Add($"Package not found: {packageId}");
            return new RepositoryRemovalResult(false, packageId, errors.ToArray());
        }

        try
        {
            // Delete the package file
            if (File.Exists(entry.PackagePath))
                File.Delete(entry.PackagePath);

            // Remove from database
            _dbContext.PackageIndexes.Remove(entry);
            await _dbContext.SaveChangesAsync();

            return new RepositoryRemovalResult(true, packageId, errors.ToArray());
        }
        catch (Exception ex)
        {
            errors.Add($"Removal failed: {ex.Message}");
            return new RepositoryRemovalResult(false, packageId, errors.ToArray());
        }
    }

    public async Task<RepositoryRefreshResult> RefreshAsync()
    {
        var errors = new List<string>();
        int scanned = 0;
        int added = 0;
        int updated = 0;
        int removed = 0;

        try
        {
            // Scan packages directory for .pfpkg files
            var packageFiles = Directory.Exists(_packagesDirectory)
                ? Directory.GetFiles(_packagesDirectory, "*.pfpkg")
                : [];

            scanned = packageFiles.Length;

            var existingIds = await _dbContext.PackageIndexes
                .Select(p => p.PackageId)
                .ToHashSetAsync();

            var filesOnDisk = new HashSet<string>();

            foreach (var packageFile in packageFiles)
            {
                filesOnDisk.Add(packageFile);

                try
                {
                    var metadata = await _packageReader.ReadMetadataAsync(packageFile);
                    if (metadata == null)
                    {
                        errors.Add($"Cannot read metadata: {packageFile}");
                        continue;
                    }

                    if (existingIds.Contains(metadata.PackageId))
                    {
                        // Update existing entry
                        var existing = await _dbContext.PackageIndexes
                            .FirstOrDefaultAsync(p => p.PackageId == metadata.PackageId);
                        if (existing != null)
                        {
                            existing.Version = metadata.Version;
                            existing.PackagePath = packageFile;
                            existing.IndexedAt = DateTime.UtcNow;
                            updated++;
                        }
                    }
                    else
                    {
                        // New package - validate and index
                        var validation = await _packageReader.ValidateAsync(packageFile);
                        if (!validation.IsValid)
                        {
                            errors.Add($"Invalid package: {metadata.PackageId} - {string.Join("; ", validation.Errors)}");
                            continue;
                        }

                        var packageHash = await ComputeFileHashAsync(packageFile);
                        var indexEntry = new PackageIndexEntity
                        {
                            PackageId = metadata.PackageId,
                            Name = metadata.Name,
                            Version = metadata.Version,
                            Category = metadata.Category.ToString(),
                            TargetAppId = metadata.TargetAppIds.FirstOrDefault() ?? string.Empty,
                            TargetAppName = metadata.TargetAppNames.FirstOrDefault() ?? string.Empty,
                            MinTargetVersion = metadata.MinTargetVersion,
                            MaxTargetVersion = metadata.MaxTargetVersion,
                            Author = metadata.Author,
                            License = metadata.License,
                            PackagePath = packageFile,
                            PackageHash = packageHash,
                            IndexedAt = DateTime.UtcNow,
                            IsValid = true
                        };
                        _dbContext.PackageIndexes.Add(indexEntry);
                        added++;
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"Refresh error for {packageFile}: {ex.Message}");
                }
            }

            // Remove packages that are in DB but not on disk
            var dbEntries = await _dbContext.PackageIndexes.ToListAsync();
            foreach (var dbEntry in dbEntries)
            {
                if (!filesOnDisk.Contains(dbEntry.PackagePath))
                {
                    _dbContext.PackageIndexes.Remove(dbEntry);
                    removed++;
                }
            }

            await _dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            errors.Add($"Refresh failed: {ex.Message}");
        }

        return new RepositoryRefreshResult(scanned, added, updated, removed, errors.ToArray());
    }

    public async Task<PackageValidationResult> VerifyPackageAsync(string packageId)
    {
        var entry = await _dbContext.PackageIndexes
            .FirstOrDefaultAsync(p => p.PackageId == packageId);

        if (entry == null)
            return new PackageValidationResult(false, [$"Package not found: {packageId}"], []);

        if (!File.Exists(entry.PackagePath))
            return new PackageValidationResult(false, [$"Package file missing: {entry.PackagePath}"], []);

        return await _packageReader.ValidateAsync(entry.PackagePath);
    }

    public async Task<SignatureVerificationResult> VerifyPackageSignatureAsync(string packageId, string publicKeyBase64)
    {
        var entry = await _dbContext.PackageIndexes
            .FirstOrDefaultAsync(p => p.PackageId == packageId);

        if (entry == null || !File.Exists(entry.PackagePath))
            return new SignatureVerificationResult(false, string.Empty, "Package not found.");

        return await _packageReader.VerifyPackageSignatureAsync(entry.PackagePath, publicKeyBase64);
    }

    public async Task<Stream> GetPayloadFileAsync(string packageId, string payloadPath)
    {
        var entry = await _dbContext.PackageIndexes
            .FirstOrDefaultAsync(p => p.PackageId == packageId);

        if (entry == null || !File.Exists(entry.PackagePath))
            throw new FileNotFoundException($"Package not found: {packageId}");

        return await _packageReader.ReadPayloadFileAsync(entry.PackagePath, payloadPath);
    }

    public async Task<List<PackageEntry>> ListPackageFilesAsync(string packageId)
    {
        var entry = await _dbContext.PackageIndexes
            .FirstOrDefaultAsync(p => p.PackageId == packageId);

        if (entry == null || !File.Exists(entry.PackagePath))
            return [];

        return await _packageReader.ListPayloadFilesAsync(entry.PackagePath);
    }

    private async Task<string> ComputeFileHashAsync(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = await sha256.ComputeHashAsync(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
