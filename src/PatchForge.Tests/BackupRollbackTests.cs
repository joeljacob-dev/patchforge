using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Services;

namespace PatchForge.Tests;

public sealed class BackupRollbackTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"pf_rollback_{Guid.NewGuid():N}");
    private readonly PatchForgeDbContext _db;
    private readonly BackupManager _backups;

    public BackupRollbackTests()
    {
        Directory.CreateDirectory(_dir);
        var options = new DbContextOptionsBuilder<PatchForgeDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_dir, "test.db")}")
            .Options;
        _db = new PatchForgeDbContext(options);
        _db.Database.EnsureCreated();
        _backups = new BackupManager(_db);
    }

    public void Dispose()
    {
        _db.Database.EnsureDeleted();
        _db.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private string WriteFile(string name, string content)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public async Task Rollback_SecondPatchOnSameOriginalFile_RestoresFile()
    {
        var file = WriteFile("settings.json", "original");

        await _backups.CreateSnapshotAsync(file, "patch-a");
        await _backups.RollbackAsync("patch-a");

        await _backups.CreateSnapshotAsync(file, "patch-b");
        File.WriteAllText(file, "modified by patch-b");

        var result = await _backups.RollbackAsync("patch-b");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(1, result.RestoredCount);
        Assert.Equal("original", File.ReadAllText(file));
    }

    [Fact]
    public async Task Rollback_TwoFilesWithIdenticalContent_RestoresBoth()
    {
        var first = WriteFile("a.dll", "same bytes");
        var second = WriteFile("b.dll", "same bytes");

        await _backups.CreateSnapshotAsync(first, "patch-c");
        await _backups.CreateSnapshotAsync(second, "patch-c");
        File.WriteAllText(first, "patched");
        File.WriteAllText(second, "patched");

        var result = await _backups.RollbackAsync("patch-c");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(2, result.RestoredCount);
        Assert.Equal("same bytes", File.ReadAllText(first));
        Assert.Equal("same bytes", File.ReadAllText(second));
    }

    [Fact]
    public async Task Rollback_FileSnapshottedTwiceBySamePatch_RestoresOriginal()
    {
        var file = WriteFile("app.config", "original");

        await _backups.CreateSnapshotAsync(file, "patch-d");
        File.WriteAllText(file, "first edit");
        await _backups.CreateSnapshotAsync(file, "patch-d");
        File.WriteAllText(file, "second edit");

        var result = await _backups.RollbackAsync("patch-d");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(1, result.RestoredCount);
        Assert.Equal("original", File.ReadAllText(file));
    }

    [Fact]
    public async Task Snapshot_DuplicateContent_StoresOneBackupFile()
    {
        var first = WriteFile("x.txt", "dedupe me");
        var second = WriteFile("y.txt", "dedupe me");

        var r1 = await _backups.CreateSnapshotAsync(first, "patch-e");
        var r2 = await _backups.CreateSnapshotAsync(second, "patch-f");

        Assert.Equal(r1.BackupPath, r2.BackupPath);
        Assert.Equal(2, await _db.BackupSnapshots.CountAsync(s => s.ContentHash == r1.ContentHash));
    }
}
