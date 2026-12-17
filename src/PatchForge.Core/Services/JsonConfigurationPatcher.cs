using System.Text.Json;
using System.Text.Json.Nodes;
using PatchForge.Core.Models;

namespace PatchForge.Core.Services;

public interface IConfigurationPatcher
{
    Task<ConfigPatchResult> PreviewPatchAsync(string configPath, JsonDocument patch);
    Task<ConfigPatchResult> ApplyPatchAsync(string configPath, JsonDocument patch, bool createBackup = true);
    Task<ConfigPatchResult> RollbackAsync(string configPath, string backupPath);
    Task<bool> ValidateConfigAsync(string configPath);
}

public record ConfigPatchResult(
    bool Success,
    string ConfigPath,
    string? OriginalContent,
    string? PatchedContent,
    string? BackupPath,
    string[] Changes,
    string[] Errors,
    string[] Warnings);

public class JsonConfigurationPatcher : IConfigurationPatcher
{
    private readonly IBackupManager _backupManager;

    public JsonConfigurationPatcher(IBackupManager backupManager)
    {
        _backupManager = backupManager;
    }

    public async Task<ConfigPatchResult> PreviewPatchAsync(string configPath, JsonDocument patch)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var changes = new List<string>();

        if (!File.Exists(configPath))
        {
            errors.Add($"Configuration file not found: {configPath}");
            return new ConfigPatchResult(false, configPath, null, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        string originalContent;
        try
        {
            originalContent = await File.ReadAllTextAsync(configPath);
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to read config file: {ex.Message}");
            return new ConfigPatchResult(false, configPath, null, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        if (!await ValidateConfigAsync(configPath))
        {
            errors.Add($"Invalid JSON in config file: {configPath}");
            return new ConfigPatchResult(false, configPath, originalContent, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        // Apply patch in-memory to preview
        var patchedNode = ApplyPatchToNode(JsonNode.Parse(originalContent)!, patch, changes, warnings);
        string patchedContent;
        try
        {
            patchedContent = patchedNode.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to serialize patched config: {ex.Message}");
            return new ConfigPatchResult(false, configPath, originalContent, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        return new ConfigPatchResult(true, configPath, originalContent, patchedContent, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
    }

    public async Task<ConfigPatchResult> ApplyPatchAsync(string configPath, JsonDocument patch, bool createBackup = true)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var changes = new List<string>();

        if (!File.Exists(configPath))
        {
            errors.Add($"Configuration file not found: {configPath}");
            return new ConfigPatchResult(false, configPath, null, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        string originalContent;
        try
        {
            originalContent = await File.ReadAllTextAsync(configPath);
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to read config file: {ex.Message}");
            return new ConfigPatchResult(false, configPath, null, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        if (!await ValidateConfigAsync(configPath))
        {
            errors.Add($"Invalid JSON in config file: {configPath}");
            return new ConfigPatchResult(false, configPath, originalContent, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        // Create backup before modifying
        string? backupPath = null;
        if (createBackup)
        {
            var backup = await _backupManager.CreateSnapshotAsync(configPath);
            if (!backup.Success)
            {
                errors.Add($"Failed to create backup: {backup.ErrorMessage}");
                return new ConfigPatchResult(false, configPath, originalContent, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
            }
            backupPath = backup.BackupPath;
            warnings.Add($"Backup created at: {backupPath}");
        }

        var patchedNode = ApplyPatchToNode(JsonNode.Parse(originalContent)!, patch, changes, warnings);
        string patchedContent;
        try
        {
            patchedContent = patchedNode.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to serialize patched config: {ex.Message}");
            return new ConfigPatchResult(false, configPath, originalContent, null, backupPath, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        try
        {
            await File.WriteAllTextAsync(configPath, patchedContent);
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to write patched config: {ex.Message}");
            return new ConfigPatchResult(false, configPath, originalContent, null, backupPath, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        return new ConfigPatchResult(true, configPath, originalContent, patchedContent, backupPath, changes.ToArray(), errors.ToArray(), warnings.ToArray());
    }

    public async Task<ConfigPatchResult> RollbackAsync(string configPath, string backupPath)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var changes = new List<string>();

        if (!File.Exists(backupPath))
        {
            errors.Add($"Backup file not found: {backupPath}");
            return new ConfigPatchResult(false, configPath, null, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        try
        {
            File.Copy(backupPath, configPath, true);
            warnings.Add($"Rolled back {configPath} from {backupPath}");
            return new ConfigPatchResult(true, configPath, null, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to rollback: {ex.Message}");
            return new ConfigPatchResult(false, configPath, null, null, null, changes.ToArray(), errors.ToArray(), warnings.ToArray());
        }
    }

    public Task<bool> ValidateConfigAsync(string configPath)
    {
        if (!File.Exists(configPath))
            return Task.FromResult(false);

        try
        {
            var content = File.ReadAllText(configPath);
            using var doc = JsonDocument.Parse(content);
            return Task.FromResult(true);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }

    private JsonNode ApplyPatchToNode(JsonNode original, JsonDocument patch, List<string> changes, List<string> warnings)
    {
        var result = original.DeepClone();

        foreach (var patchProp in patch.RootElement.EnumerateObject())
        {
            var propName = patchProp.Name;
            var patchValue = JsonNode.Parse(patchProp.Value.GetRawText());

            if (result is JsonObject obj && obj.ContainsKey(propName))
            {
                var existing = obj[propName];
                if (patchValue is JsonObject patchObj && existing is JsonObject existingObj)
                {
                    // Recursive merge for objects
                    MergeJsonObjects(existingObj, patchObj, changes, propName);
                }
                else
                {
                    // Replace primitive or array
                    obj[propName] = patchValue;
                    changes.Add($"Replaced property: {propName} = {patchValue?.ToJsonString()}");
                }
            }
            else
            {
                // New property
                if (result is JsonObject newObj)
                {
                    newObj[propName] = patchValue;
                    changes.Add($"Added property: {propName} = {patchValue?.ToJsonString()}");
                    warnings.Add($"New property added: {propName}");
                }
            }
        }

        return result;
    }

    private void MergeJsonObjects(JsonObject target, JsonObject source, List<string> changes, string prefix = "")
    {
        foreach (var sourceProp in source)
        {
            var propName = $"{prefix}.{sourceProp.Key}";
            if (target.ContainsKey(sourceProp.Key))
            {
                var existing = target[sourceProp.Key];
                if (sourceProp.Value is JsonObject sourceObj && existing is JsonObject existingObj)
                {
                    MergeJsonObjects(existingObj, sourceObj, changes, propName);
                }
                else
                {
                    target[sourceProp.Key] = sourceProp.Value.DeepClone();
                    changes.Add($"Merged property: {propName} = {sourceProp.Value?.ToJsonString()}");
                }
            }
            else
            {
                target[sourceProp.Key] = sourceProp.Value.DeepClone();
                changes.Add($"Added nested property: {propName} = {sourceProp.Value?.ToJsonString()}");
            }
        }
    }
}