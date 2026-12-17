using System.IO;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.Tests;

public class BackupIntegrityTests
{
    private readonly string _testDbPath;
    private readonly PatchForgeDbContext _dbContext;
    private readonly BackupManager _backupManager;

    public BackupIntegrityTests()
    {
        _testDbPath = Path.Combine(Path.GetTempPath(), $"test_backup_{Guid.NewGuid():N}.db");
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<PatchForgeDbContext>()
            .UseSqlite($"Data Source={_testDbPath}")
            .Options;
        _dbContext = new PatchForgeDbContext(options);
        _dbContext.Database.EnsureCreated();
        _backupManager = new BackupManager(_dbContext);
    }

    [Fact]
    public async Task CreateSnapshot_ValidFile_ReturnsBackupWithCorrectHash()
    {
        var testFile = Path.Combine(Path.GetTempPath(), $"test_backup_{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(testFile, "test content for backup integrity");

        try
        {
            var result = await _backupManager.CreateSnapshotAsync(testFile, "test-patch");

            Assert.True(result.Success, $"Backup failed: {result.ErrorMessage}");
            Assert.NotEmpty(result.BackupPath);
            Assert.NotEmpty(result.ContentHash);
            Assert.Equal(64, result.ContentHash.Length);
            Assert.True(File.Exists(result.BackupPath));

            var backupContent = await File.ReadAllTextAsync(result.BackupPath);
            Assert.Equal("test content for backup integrity", backupContent);
        }
        finally
        {
            if (File.Exists(testFile)) File.Delete(testFile);
        }
    }

    [Fact]
    public async Task CreateSnapshot_DuplicateContent_ReusesExistingBackup()
    {
        var testFile1 = Path.Combine(Path.GetTempPath(), $"test_dup1_{Guid.NewGuid():N}.txt");
        var testFile2 = Path.Combine(Path.GetTempPath(), $"test_dup2_{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(testFile1, "identical content");
        await File.WriteAllTextAsync(testFile2, "identical content");

        try
        {
            var result1 = await _backupManager.CreateSnapshotAsync(testFile1, "patch-1");
            var result2 = await _backupManager.CreateSnapshotAsync(testFile2, "patch-2");

            Assert.True(result1.Success, $"Backup 1 failed: {result1.ErrorMessage}");
            Assert.True(result2.Success, $"Backup 2 failed: {result2.ErrorMessage}");
            Assert.Equal(result1.ContentHash, result2.ContentHash);
            Assert.Equal(result1.BackupPath, result2.BackupPath);
        }
        finally
        {
            if (File.Exists(testFile1)) File.Delete(testFile1);
            if (File.Exists(testFile2)) File.Delete(testFile2);
        }
    }

    [Fact]
    public async Task CreateSnapshot_NonexistentFile_ReturnsFailure()
    {
        var result = await _backupManager.CreateSnapshotAsync(@"C:\nonexistent\file.txt", "test-patch");

        Assert.False(result.Success);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public async Task Rollback_RestoresOriginalContent()
    {
        var testFile = Path.Combine(Path.GetTempPath(), $"test_rollback_{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(testFile, "original content");

        try
        {
            var backup = await _backupManager.CreateSnapshotAsync(testFile, "test-patch");
            Assert.True(backup.Success, $"Backup failed: {backup.ErrorMessage}");

            await File.WriteAllTextAsync(testFile, "modified content");
            Assert.Equal("modified content", await File.ReadAllTextAsync(testFile));

            var rollback = await _backupManager.RollbackAsync("test-patch");

            Assert.True(rollback.Success, $"Rollback failed: {rollback.ErrorMessage}");
            Assert.Equal(1, rollback.RestoredCount);
            Assert.Equal("original content", await File.ReadAllTextAsync(testFile));
        }
        finally
        {
            if (File.Exists(testFile)) File.Delete(testFile);
        }
    }

    [Fact]
    public async Task Rollback_NonexistentPatch_ReturnsFailure()
    {
        var rollback = await _backupManager.RollbackAsync("nonexistent-patch");

        Assert.False(rollback.Success);
        Assert.Equal(0, rollback.RestoredCount);
    }

    [Fact]
    public async Task BackupSnapshot_RetainsContentHash()
    {
        var testFile = Path.Combine(Path.GetTempPath(), $"test_hash_{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(testFile, "hash verification content");

        try
        {
            var result = await _backupManager.CreateSnapshotAsync(testFile, "test-patch");
            Assert.True(result.Success, $"Backup failed: {result.ErrorMessage}");

            var snapshots = await _backupManager.GetSnapshotsForPatchAsync("test-patch");

            Assert.Single(snapshots);
            Assert.Equal(result.ContentHash, snapshots[0].ContentHash);
            Assert.Equal(testFile, snapshots[0].FilePath);
        }
        finally
        {
            if (File.Exists(testFile)) File.Delete(testFile);
        }
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        try
        {
            if (File.Exists(_testDbPath)) File.Delete(_testDbPath);
        }
        catch { }
    }
}

public class ConfigurationPatcherTests : IDisposable
{
    private readonly string _testDbPath;
    private readonly PatchForgeDbContext _dbContext;
    private readonly BackupManager _backupManager;
    private readonly IConfigurationPatcher _configPatcher;
    private readonly string _testConfigPath;

    public ConfigurationPatcherTests()
    {
        _testDbPath = Path.Combine(Path.GetTempPath(), $"test_config_db_{Guid.NewGuid():N}.db");
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<PatchForgeDbContext>()
            .UseSqlite($"Data Source={_testDbPath}")
            .Options;
        _dbContext = new PatchForgeDbContext(options);
        _dbContext.Database.EnsureCreated();
        _backupManager = new BackupManager(_dbContext);
        _configPatcher = new JsonConfigurationPatcher(_backupManager);
        _testConfigPath = Path.Combine(Path.GetTempPath(), $"test_config_{Guid.NewGuid():N}.json");
    }

    [Fact]
    public async Task PreviewPatch_ValidConfigAndPatch_ReturnsPreview()
    {
        var config = new { version = "1.0", settings = new { theme = "light", fontSize = 12 } };
        await File.WriteAllTextAsync(_testConfigPath, JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));

        var patchDoc = JsonDocument.Parse(@"{ ""settings"": { ""theme"": ""dark"" } }");

        try
        {
            var result = await _configPatcher.PreviewPatchAsync(_testConfigPath, patchDoc);

            Assert.True(result.Success);
            Assert.NotNull(result.PatchedContent);
            Assert.Contains("dark", result.PatchedContent);
            Assert.Single(result.Changes);
        }
        finally
        {
            if (File.Exists(_testConfigPath)) File.Delete(_testConfigPath);
        }
    }

    [Fact]
    public async Task ApplyPatch_ValidConfigAndPatch_AppliesChangesAndCreatesBackup()
    {
        var config = new { version = "1.0", settings = new { theme = "light", fontSize = 12 } };
        await File.WriteAllTextAsync(_testConfigPath, JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));

        var patchDoc = JsonDocument.Parse(@"{ ""settings"": { ""theme"": ""dark"" } }");

        try
        {
            var result = await _configPatcher.ApplyPatchAsync(_testConfigPath, patchDoc);

            Assert.True(result.Success);
            Assert.NotNull(result.BackupPath);
            Assert.True(File.Exists(result.BackupPath));
            Assert.Contains("dark", result.PatchedContent);

            var modifiedContent = await File.ReadAllTextAsync(_testConfigPath);
            Assert.Contains("dark", modifiedContent);
        }
        finally
        {
            if (File.Exists(_testConfigPath)) File.Delete(_testConfigPath);
        }
    }

    [Fact]
    public async Task ApplyPatch_ThenRollback_RestoresOriginal()
    {
        var config = new { version = "1.0", settings = new { theme = "light" } };
        await File.WriteAllTextAsync(_testConfigPath, JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));

        var patchDoc = JsonDocument.Parse(@"{ ""settings"": { ""theme"": ""dark"" } }");

        try
        {
            var applyResult = await _configPatcher.ApplyPatchAsync(_testConfigPath, patchDoc);
            Assert.True(applyResult.Success);
            Assert.NotNull(applyResult.BackupPath);

            var modifiedContent = await File.ReadAllTextAsync(_testConfigPath);
            Assert.Contains("dark", modifiedContent);

            var rollbackResult = await _configPatcher.RollbackAsync(_testConfigPath, applyResult.BackupPath!);

            Assert.True(rollbackResult.Success);
            var restoredContent = await File.ReadAllTextAsync(_testConfigPath);
            Assert.Contains("light", restoredContent);
            Assert.DoesNotContain("dark", restoredContent);
        }
        finally
        {
            if (File.Exists(_testConfigPath)) File.Delete(_testConfigPath);
        }
    }

    [Fact]
    public async Task ApplyPatch_NonexistentConfig_ReturnsFailure()
    {
        var patchDoc = JsonDocument.Parse(@"{ ""theme"": ""dark"" }");
        var result = await _configPatcher.ApplyPatchAsync(@"C:\nonexistent\config.json", patchDoc);

        Assert.False(result.Success);
        Assert.NotNull(result.Errors);
    }

    [Fact]
    public async Task ValidateConfig_ValidJson_ReturnsTrue()
    {
        await File.WriteAllTextAsync(_testConfigPath, @"{ ""key"": ""value"" }");

        try
        {
            var result = await _configPatcher.ValidateConfigAsync(_testConfigPath);
            Assert.True(result);
        }
        finally
        {
            if (File.Exists(_testConfigPath)) File.Delete(_testConfigPath);
        }
    }

    [Fact]
    public async Task ValidateConfig_InvalidJson_ReturnsFalse()
    {
        await File.WriteAllTextAsync(_testConfigPath, @"{ invalid json }");

        try
        {
            var result = await _configPatcher.ValidateConfigAsync(_testConfigPath);
            Assert.False(result);
        }
        finally
        {
            if (File.Exists(_testConfigPath)) File.Delete(_testConfigPath);
        }
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        try
        {
            if (File.Exists(_testDbPath)) File.Delete(_testDbPath);
        }
        catch { }
    }
}