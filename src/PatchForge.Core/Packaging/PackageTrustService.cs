using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Models;

namespace PatchForge.Core.Packaging;

public enum PackageTrustLevel
{
    Unknown,
    CommunityVerified,
    Official,
    Revoked
}

public record PublisherTrust(
    string KeyId,
    string PublisherName,
    PackageTrustLevel TrustLevel,
    DateTime TrustedSince,
    DateTime? RevokedAt,
    string? RevocationReason,
    string Source);

public record PackageTrustResult(
    string PackageId,
    PackageTrustLevel TrustLevel,
    string SignerKeyId,
    bool IsSigned,
    string? SignatureError,
    string? RevocationReason,
    string Reason);

public interface IPackageTrustService
{
    /// <summary>
    /// Evaluates the trust level of a package based on its signature and the publisher's trust status.
    /// </summary>
    Task<PackageTrustResult> EvaluatePackageTrustAsync(string packageId, string signerKeyId, bool isSigned, string? signatureError);

    /// <summary>
    /// Registers or updates a publisher's trust level.
    /// </summary>
    Task RegisterPublisherTrustAsync(string keyId, string publisherName, PackageTrustLevel trustLevel, string source);

    /// <summary>
    /// Revokes a publisher's trust.
    /// </summary>
    Task RevokePublisherTrustAsync(string keyId, string reason);

    /// <summary>
    /// Gets the trust level for a publisher key.
    /// </summary>
    Task<PublisherTrust?> GetPublisherTrustAsync(string keyId);

    /// <summary>
    /// Lists all registered publishers.
    /// </summary>
    Task<List<PublisherTrust>> ListPublishersAsync();

    /// <summary>
    /// Checks if a package can be installed based on trust level.
    /// Unknown packages require explicit user approval.
    /// Revoked packages cannot be installed.
    /// </summary>
    Task<bool> CanInstallAsync(PackageTrustResult trustResult, bool userExplicitlyApproved);
}

public class PackageTrustService : IPackageTrustService
{
    private readonly PatchForgeDbContext _dbContext;
    private readonly Dictionary<string, PublisherTrust> _trustStore = new();

    public PackageTrustService(PatchForgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PackageTrustResult> EvaluatePackageTrustAsync(
        string packageId,
        string signerKeyId,
        bool isSigned,
        string? signatureError)
    {
        // Not signed at all
        if (!isSigned)
        {
            return new PackageTrustResult(
                packageId,
                PackageTrustLevel.Unknown,
                string.Empty,
                false,
                "Package is not signed.",
                null,
                "Package has no digital signature. Origin cannot be verified.");
        }

        // Signature verification failed
        if (!string.IsNullOrEmpty(signatureError))
        {
            return new PackageTrustResult(
                packageId,
                PackageTrustLevel.Unknown,
                signerKeyId,
                true,
                signatureError,
                null,
                $"Signature verification failed: {signatureError}");
        }

        // Check publisher trust
        var publisherTrust = await GetPublisherTrustAsync(signerKeyId);
        if (publisherTrust == null)
        {
            return new PackageTrustResult(
                packageId,
                PackageTrustLevel.Unknown,
                signerKeyId,
                true,
                null,
                null,
                "Package is signed but publisher key is not registered. Origin cannot be verified.");
        }

        // Check revocation
        if (publisherTrust.TrustLevel == PackageTrustLevel.Revoked || publisherTrust.RevokedAt.HasValue)
        {
            return new PackageTrustResult(
                packageId,
                PackageTrustLevel.Revoked,
                signerKeyId,
                true,
                null,
                publisherTrust.RevocationReason,
                $"Publisher '{publisherTrust.PublisherName}' is revoked: {publisherTrust.RevocationReason}");
        }

        return new PackageTrustResult(
            packageId,
            publisherTrust.TrustLevel,
            signerKeyId,
            true,
            null,
            null,
            $"Package signed by trusted publisher '{publisherTrust.PublisherName}' ({publisherTrust.TrustLevel}).");
    }

    public async Task RegisterPublisherTrustAsync(
        string keyId,
        string publisherName,
        PackageTrustLevel trustLevel,
        string source)
    {
        var now = DateTime.UtcNow;
        var trust = new PublisherTrust(
            keyId,
            publisherName,
            trustLevel,
            now,
            null,
            null,
            source);

        _trustStore[keyId] = trust;

        // Persist to database
        var existing = await _dbContext.PublisherTrusts
            .FirstOrDefaultAsync(p => p.KeyId == keyId);

        if (existing != null)
        {
            existing.PublisherName = publisherName;
            existing.TrustLevel = trustLevel.ToString();
            existing.TrustedSince = now;
            existing.RevokedAt = null;
            existing.RevocationReason = null;
            existing.Source = source;
        }
        else
        {
            _dbContext.PublisherTrusts.Add(new PublisherTrustEntity
            {
                KeyId = keyId,
                PublisherName = publisherName,
                TrustLevel = trustLevel.ToString(),
                TrustedSince = now,
                Source = source
            });
        }

        await _dbContext.SaveChangesAsync();
    }

    public async Task RevokePublisherTrustAsync(string keyId, string reason)
    {
        if (_trustStore.TryGetValue(keyId, out var trust))
        {
            var now = DateTime.UtcNow;
            var revoked = trust with
            {
                TrustLevel = PackageTrustLevel.Revoked,
                RevokedAt = now,
                RevocationReason = reason
            };
            _trustStore[keyId] = revoked;
        }

        var existing = await _dbContext.PublisherTrusts
            .FirstOrDefaultAsync(p => p.KeyId == keyId);

        if (existing != null)
        {
            existing.TrustLevel = PackageTrustLevel.Revoked.ToString();
            existing.RevokedAt = DateTime.UtcNow;
            existing.RevocationReason = reason;
            await _dbContext.SaveChangesAsync();
        }
    }

    public async Task<PublisherTrust?> GetPublisherTrustAsync(string keyId)
    {
        if (_trustStore.TryGetValue(keyId, out var trust))
            return trust;

        var existing = await _dbContext.PublisherTrusts
            .FirstOrDefaultAsync(p => p.KeyId == keyId);

        if (existing != null)
        {
            var trustLevel = Enum.Parse<PackageTrustLevel>(existing.TrustLevel);
            var publisherTrust = new PublisherTrust(
                existing.KeyId,
                existing.PublisherName,
                trustLevel,
                existing.TrustedSince,
                existing.RevokedAt,
                existing.RevocationReason,
                existing.Source);

            _trustStore[keyId] = publisherTrust;
            return publisherTrust;
        }

        return null;
    }

    public async Task<List<PublisherTrust>> ListPublishersAsync()
    {
        var dbPublishers = await _dbContext.PublisherTrusts.ToListAsync();
        foreach (var p in dbPublishers)
        {
            if (!_trustStore.ContainsKey(p.KeyId))
            {
                var trustLevel = Enum.Parse<PackageTrustLevel>(p.TrustLevel);
                _trustStore[p.KeyId] = new PublisherTrust(
                    p.KeyId,
                    p.PublisherName,
                    trustLevel,
                    p.TrustedSince,
                    p.RevokedAt,
                    p.RevocationReason,
                    p.Source);
            }
        }

        return _trustStore.Values.ToList();
    }

    public async Task<bool> CanInstallAsync(PackageTrustResult trustResult, bool userExplicitlyApproved)
    {
        // Revoked packages can never be installed
        if (trustResult.TrustLevel == PackageTrustLevel.Revoked)
            return false;

        // Unknown packages require explicit user approval
        if (trustResult.TrustLevel == PackageTrustLevel.Unknown)
            return userExplicitlyApproved;

        // Community verified and Official can be installed
        return true;
    }
}
