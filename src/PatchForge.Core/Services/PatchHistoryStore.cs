using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Models;

namespace PatchForge.Core.Services;

public interface IPatchHistoryStore
{
    Task RecordAsync(PatchHistoryEntry entry);
    Task<List<PatchHistoryEntry>> GetHistoryForAppAsync(string appId);
    Task<List<PatchHistoryEntry>> GetAllHistoryAsync(int limit = 100);
    Task<List<PatchHistoryEntry>> GetHistoryForPatchAsync(string patchId);
}

public class PatchHistoryStore : IPatchHistoryStore
{
    private readonly PatchForgeDbContext _dbContext;

    public PatchHistoryStore(PatchForgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task RecordAsync(PatchHistoryEntry entry)
    {
        var entity = new PatchHistoryEntity
        {
            PatchId = entry.PatchId,
            PatchName = entry.PatchName,
            TargetAppId = entry.TargetAppId,
            TargetAppName = entry.TargetAppName,
            Timestamp = entry.Timestamp,
            Operation = entry.Operation.ToString(),
            Success = entry.Success,
            ErrorMessage = entry.ErrorMessage,
            AffectedFilesJson = System.Text.Json.JsonSerializer.Serialize(entry.AffectedFiles)
        };

        _dbContext.PatchHistory.Add(entity);
        await _dbContext.SaveChangesAsync();
    }

    public async Task<List<PatchHistoryEntry>> GetHistoryForAppAsync(string appId)
    {
        var entities = await _dbContext.PatchHistory
            .Where(h => h.TargetAppId == appId)
            .OrderByDescending(h => h.Timestamp)
            .ToListAsync();

        return entities.Select(MapToEntry).ToList();
    }

    public async Task<List<PatchHistoryEntry>> GetAllHistoryAsync(int limit = 100)
    {
        var entities = await _dbContext.PatchHistory
            .OrderByDescending(h => h.Timestamp)
            .Take(limit)
            .ToListAsync();

        return entities.Select(MapToEntry).ToList();
    }

    public async Task<List<PatchHistoryEntry>> GetHistoryForPatchAsync(string patchId)
    {
        var entities = await _dbContext.PatchHistory
            .Where(h => h.PatchId == patchId)
            .OrderByDescending(h => h.Timestamp)
            .ToListAsync();

        return entities.Select(MapToEntry).ToList();
    }

    private PatchHistoryEntry MapToEntry(PatchHistoryEntity entity)
    {
        var affectedFiles = System.Text.Json.JsonSerializer.Deserialize<string[]>(entity.AffectedFilesJson) ?? [];
        return new PatchHistoryEntry(
            entity.Id,
            entity.PatchId,
            entity.PatchName,
            entity.TargetAppId,
            entity.TargetAppName,
            entity.Timestamp,
            Enum.Parse<PatchOperationType>(entity.Operation),
            entity.Success,
            entity.ErrorMessage,
            affectedFiles);
    }
}