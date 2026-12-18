using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Models;

namespace PatchForge.Core.Data;

public class PatchForgeDbContext : DbContext
{
    public DbSet<InstalledAppEntity> InstalledApps => Set<InstalledAppEntity>();
    public DbSet<PatchManifestEntity> PatchManifests => Set<PatchManifestEntity>();
    public DbSet<PatchHistoryEntity> PatchHistory => Set<PatchHistoryEntity>();
    public DbSet<BackupSnapshotEntity> BackupSnapshots => Set<BackupSnapshotEntity>();
    public DbSet<RepositoryEntity> Repositories => Set<RepositoryEntity>();
    public DbSet<PackageIndexEntity> PackageIndexes => Set<PackageIndexEntity>();
    public DbSet<PatchProfileEntity> PatchProfiles => Set<PatchProfileEntity>();
    public DbSet<PublisherTrustEntity> PublisherTrusts => Set<PublisherTrustEntity>();
    public DbSet<RemoteRepositoryEntity> RemoteRepositories => Set<RemoteRepositoryEntity>();

    public PatchForgeDbContext(DbContextOptions<PatchForgeDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InstalledAppEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(256);
            entity.Property(e => e.Version).HasMaxLength(64);
            entity.Property(e => e.Publisher).HasMaxLength(256);
            entity.Property(e => e.InstallPath).HasMaxLength(512);
            entity.Property(e => e.ExecutablePath).HasMaxLength(512);
            entity.HasIndex(e => e.Name);
        });

        modelBuilder.Entity<PatchManifestEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(256);
            entity.Property(e => e.Version).HasMaxLength(64);
            entity.Property(e => e.TargetAppId).IsRequired().HasMaxLength(128);
            entity.Property(e => e.ManifestJson).IsRequired();
            entity.HasIndex(e => e.TargetAppId);
        });

        modelBuilder.Entity<PatchHistoryEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.PatchId).IsRequired().HasMaxLength(128);
            entity.Property(e => e.TargetAppId).IsRequired().HasMaxLength(128);
            entity.Property(e => e.AffectedFilesJson).HasMaxLength(4096);
            entity.HasIndex(e => e.Timestamp);
        });

        modelBuilder.Entity<BackupSnapshotEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FilePath).IsRequired().HasMaxLength(512);
            entity.Property(e => e.ContentHash).IsRequired().HasMaxLength(64);
            entity.Property(e => e.BackupPath).IsRequired().HasMaxLength(512);
            entity.HasIndex(e => e.ContentHash);
        });

        modelBuilder.Entity<RepositoryEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(256);
            entity.Property(e => e.Url).IsRequired().HasMaxLength(512);
            entity.Property(e => e.LastIndexed).IsRequired(false);
        });
    }
}

public class InstalledAppEntity
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string InstallPath { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
    public bool IsStoreApp { get; set; }
    public string? UninstallString { get; set; }
    public DateTime LastSeen { get; set; } = DateTime.UtcNow;
}

public class PatchManifestEntity
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string TargetAppId { get; set; } = string.Empty;
    public string TargetAppName { get; set; } = string.Empty;
    public string ManifestJson { get; set; } = string.Empty;
    public string ManifestHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime IndexedAt { get; set; } = DateTime.UtcNow;
    public bool IsEnabled { get; set; } = true;
}

public class PatchHistoryEntity
{
    public long Id { get; set; }
    public string PatchId { get; set; } = string.Empty;
    public string PatchName { get; set; } = string.Empty;
    public string TargetAppId { get; set; } = string.Empty;
    public string TargetAppName { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string Operation { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public string AffectedFilesJson { get; set; } = "[]";
}

public class BackupSnapshotEntity
{
    public long Id { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string ContentHash { get; set; } = string.Empty;
    public string BackupPath { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? PatchId { get; set; }
}

public class RepositoryEntity
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Type { get; set; } = "github";
    public bool IsEnabled { get; set; } = true;
    public DateTime? LastIndexed { get; set; }
    public string? LastError { get; set; }
}

public class PackageIndexEntity
{
    public long Id { get; set; }
    public string PackageId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string TargetAppId { get; set; } = string.Empty;
    public string TargetAppName { get; set; } = string.Empty;
    public string MinTargetVersion { get; set; } = string.Empty;
    public string MaxTargetVersion { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string License { get; set; } = string.Empty;
    public string PackagePath { get; set; } = string.Empty;
    public string PackageHash { get; set; } = string.Empty;
    public DateTime IndexedAt { get; set; } = DateTime.UtcNow;
    public bool IsValid { get; set; } = true;
}

public class PatchProfileEntity
{
    public long Id { get; set; }
    public string ProfileId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string EnabledPackageIds { get; set; } = "[]";
    public string DisabledPackageIds { get; set; } = "[]";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastModifiedAt { get; set; } = DateTime.UtcNow;
    public bool IsBuiltIn { get; set; } = false;
}

public class PublisherTrustEntity
{
    public long Id { get; set; }
    public string KeyId { get; set; } = string.Empty;
    public string PublisherName { get; set; } = string.Empty;
    public string TrustLevel { get; set; } = string.Empty;
    public DateTime TrustedSince { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAt { get; set; }
    public string? RevocationReason { get; set; }
    public string Source { get; set; } = string.Empty;
    public string? PublicKeyPem { get; set; }
}

public class RemoteRepositoryEntity
{
    public long Id { get; set; }
    public string RepositoryId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string TrustLevel { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public DateTime? LastIndexed { get; set; }
    public string? LastError { get; set; }
    public string? SignerKeyId { get; set; }
    public int PackageCount { get; set; } = 0;
}