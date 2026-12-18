using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Models;

namespace PatchForge.Core.Services;

public interface IBackupManager
{
    Task<BackupResult> CreateSnapshotAsync(string filePath, string? patchId = null);
    Task<RollbackResult> RollbackAsync(string patchId);
    Task<List<BackupSnapshotEntity>> GetSnapshotsForPatchAsync(string patchId);
    string GetBackupDirectory();

    /// <summary>
    /// Records that a file did not exist before a patch, so rolling the patch back deletes it.
    /// </summary>
    Task RecordAbsentFileAsync(string filePath, string patchId);

    /// <summary>
    /// Forgets a patch's snapshots once they have been restored, so a later install starts fresh.
    /// </summary>
    Task DiscardSnapshotsAsync(string patchId);
}

public record BackupResult(
    bool Success,
    string OriginalPath,
    string BackupPath,
    string ContentHash,
    string? ErrorMessage);

public record RollbackResult(
    bool Success,
    int RestoredCount,
    int FailedCount,
    string? ErrorMessage);

public class BackupManager : IBackupManager
{
    private readonly PatchForgeDbContext _dbContext;
    private readonly string _backupRoot;

    public BackupManager(PatchForgeDbContext dbContext, string? backupRoot = null)
    {
        _dbContext = dbContext;
        _backupRoot = backupRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PatchForge",
            "Backups");
        Directory.CreateDirectory(_backupRoot);
    }

    public async Task<BackupResult> CreateSnapshotAsync(string filePath, string? patchId = null)
    {
        if (!File.Exists(filePath))
            return new BackupResult(false, filePath, string.Empty, string.Empty, "Source file does not exist");

        try
        {
            var contentHash = await ComputeFileHashAsync(filePath);
            var existingSnapshot = await _dbContext.BackupSnapshots
                .FirstOrDefaultAsync(s => s.ContentHash == contentHash);

            // Storage is content-addressed (one backup file per unique content), but every
            // file/patch pair gets its own record so rollback can find and restore it.
            string backupPath;
            if (existingSnapshot != null && File.Exists(existingSnapshot.BackupPath))
            {
                backupPath = existingSnapshot.BackupPath;
            }
            else
            {
                // Named by content hash so different contents can never overwrite each other.
                backupPath = Path.Combine(_backupRoot, $"{contentHash}_{Path.GetFileName(filePath)}");
                if (!File.Exists(backupPath))
                    File.Copy(filePath, backupPath);
            }

            var alreadyRecorded = await _dbContext.BackupSnapshots.AnyAsync(s =>
                s.PatchId == patchId && s.FilePath == filePath && s.ContentHash == contentHash);
            if (!alreadyRecorded)
            {
                _dbContext.BackupSnapshots.Add(new BackupSnapshotEntity
                {
                    FilePath = filePath,
                    ContentHash = contentHash,
                    BackupPath = backupPath,
                    FileSize = new FileInfo(filePath).Length,
                    PatchId = patchId,
                    CreatedAt = DateTime.UtcNow
                });
                await _dbContext.SaveChangesAsync();
            }
            return new BackupResult(true, filePath, backupPath, contentHash, null);
        }
        catch (Exception ex)
        {
            return new BackupResult(false, filePath, string.Empty, string.Empty, ex.Message);
        }
    }

    public async Task<RollbackResult> RollbackAsync(string patchId)
    {
        // A file snapshotted more than once by the same patch is restored to its earliest
        // (pre-patch) state.
        var snapshots = (await _dbContext.BackupSnapshots
                .Where(s => s.PatchId == patchId)
                .ToListAsync())
            .GroupBy(s => s.FilePath, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderBy(s => s.CreatedAt).ThenBy(s => s.Id).First())
            .ToList();

        if (snapshots.Count == 0)
            return new RollbackResult(false, 0, 0, "No snapshots found for patch");

        int restored = 0;
        int failed = 0;
        string? lastError = null;

        foreach (var snapshot in snapshots)
        {
            try
            {
                if (snapshot.BackupPath.Length == 0)
                {
                    // The file did not exist before the patch.
                    if (File.Exists(snapshot.FilePath))
                        File.Delete(snapshot.FilePath);
                    restored++;
                }
                else if (File.Exists(snapshot.BackupPath))
                {
                    File.Copy(snapshot.BackupPath, snapshot.FilePath, true);
                    restored++;
                }
                else
                {
                    failed++;
                    lastError = $"Backup file not found: {snapshot.BackupPath}";
                }
            }
            catch (Exception ex)
            {
                failed++;
                lastError = ex.Message;
            }
        }

        return new RollbackResult(failed == 0, restored, failed, lastError);
    }

    public async Task<List<BackupSnapshotEntity>> GetSnapshotsForPatchAsync(string patchId)
    {
        return await _dbContext.BackupSnapshots
            .Where(s => s.PatchId == patchId)
            .OrderBy(s => s.CreatedAt)
            .ToListAsync();
    }

    public string GetBackupDirectory() => _backupRoot;

    public async Task RecordAbsentFileAsync(string filePath, string patchId)
    {
        if (await _dbContext.BackupSnapshots.AnyAsync(s => s.PatchId == patchId && s.FilePath == filePath))
            return;

        _dbContext.BackupSnapshots.Add(new BackupSnapshotEntity
        {
            FilePath = filePath,
            ContentHash = string.Empty,
            BackupPath = string.Empty,
            FileSize = 0,
            PatchId = patchId,
            CreatedAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync();
    }

    public async Task DiscardSnapshotsAsync(string patchId)
    {
        var snapshots = await _dbContext.BackupSnapshots.Where(s => s.PatchId == patchId).ToListAsync();
        if (snapshots.Count == 0)
            return;

        _dbContext.BackupSnapshots.RemoveRange(snapshots);
        await _dbContext.SaveChangesAsync();
        // Backup files are content-addressed and may be shared, so they are left in place.
    }

    private async Task<string> ComputeFileHashAsync(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = await sha256.ComputeHashAsync(stream);
        return Convert.ToHexString(hash);
    }
}