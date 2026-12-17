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

    public BackupManager(PatchForgeDbContext dbContext)
    {
        _dbContext = dbContext;
        _backupRoot = Path.Combine(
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

            string backupPath;
            if (existingSnapshot != null && File.Exists(existingSnapshot.BackupPath))
            {
                backupPath = existingSnapshot.BackupPath;
            }
            else
            {
                var relativePath = filePath.Replace(Path.DirectorySeparatorChar, '_').Replace(":", "");
                var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
                var fileName = $"{timestamp}_{Path.GetFileName(filePath)}_{relativePath}";
                backupPath = Path.Combine(_backupRoot, fileName);

                Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
                File.Copy(filePath, backupPath, true);

                var snapshot = new BackupSnapshotEntity
                {
                    FilePath = filePath,
                    ContentHash = contentHash,
                    BackupPath = backupPath,
                    FileSize = new FileInfo(filePath).Length,
                    PatchId = patchId
                };
                _dbContext.BackupSnapshots.Add(snapshot);
            }

            await _dbContext.SaveChangesAsync();
            return new BackupResult(true, filePath, backupPath, contentHash, null);
        }
        catch (Exception ex)
        {
            return new BackupResult(false, filePath, string.Empty, string.Empty, ex.Message);
        }
    }

    public async Task<RollbackResult> RollbackAsync(string patchId)
    {
        var snapshots = await _dbContext.BackupSnapshots
            .Where(s => s.PatchId == patchId)
            .ToListAsync();

        if (snapshots.Count == 0)
            return new RollbackResult(false, 0, 0, "No snapshots found for patch");

        int restored = 0;
        int failed = 0;
        string? lastError = null;

        foreach (var snapshot in snapshots)
        {
            try
            {
                if (File.Exists(snapshot.BackupPath))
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

    private async Task<string> ComputeFileHashAsync(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = await sha256.ComputeHashAsync(stream);
        return Convert.ToHexString(hash);
    }
}