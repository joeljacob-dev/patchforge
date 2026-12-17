using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;

namespace PatchForge.Core.Packaging;

public enum ProfileType
{
    Default,
    Minimal,
    VisualCustomization,
    Advanced,
    Custom
}

public record PatchProfile(
    string Id,
    string Name,
    ProfileType Type,
    string Description,
    List<string> EnabledPackageIds,
    List<string> DisabledPackageIds,
    DateTime CreatedAt,
    DateTime LastModifiedAt,
    bool IsBuiltIn);

public record ProfileApplyResult(
    bool Success,
    string ProfileId,
    string[] EnabledPackages,
    string[] DisabledPackages,
    string[] Errors,
    string[] Warnings);

public interface IPatchProfileManager
{
    Task<PatchProfile> CreateProfileAsync(string name, ProfileType type, string? description = null);
    Task<PatchProfile?> GetProfileAsync(string profileId);
    Task<List<PatchProfile>> ListProfilesAsync();
    Task<bool> DeleteProfileAsync(string profileId);
    Task<ProfileApplyResult> EnablePackageInProfileAsync(string profileId, string packageId);
    Task<ProfileApplyResult> DisablePackageInProfileAsync(string profileId, string packageId);
    Task<ProfileApplyResult> ApplyProfileAsync(string profileId);
    Task<List<string>> GetEnabledPackagesAsync(string profileId);
    Task<List<string>> GetDisabledPackagesAsync(string profileId);
    Task<bool> IsPackageEnabledInProfileAsync(string profileId, string packageId);
}

public class PatchProfileManager : IPatchProfileManager
{
    private readonly PatchForgeDbContext _dbContext;
    private readonly Dictionary<string, PatchProfileEntity> _profiles = new();

    public PatchProfileManager(PatchForgeDbContext dbContext)
    {
        _dbContext = dbContext;
        InitializeBuiltInProfiles();
    }

    private void InitializeBuiltInProfiles()
    {
        var now = DateTime.UtcNow;

        _profiles["default"] = new PatchProfileEntity
        {
            ProfileId = "default",
            Name = "Default",
            Type = ProfileType.Default.ToString(),
            Description = "Standard profile with recommended patches",
            EnabledPackageIds = "[]",
            DisabledPackageIds = "[]",
            CreatedAt = now,
            LastModifiedAt = now,
            IsBuiltIn = true
        };

        _profiles["minimal"] = new PatchProfileEntity
        {
            ProfileId = "minimal",
            Name = "Minimal Modifications",
            Type = ProfileType.Minimal.ToString(),
            Description = "Only essential functionality patches, no visual changes",
            EnabledPackageIds = "[]",
            DisabledPackageIds = "[]",
            CreatedAt = now,
            LastModifiedAt = now,
            IsBuiltIn = true
        };

        _profiles["visual-customization"] = new PatchProfileEntity
        {
            ProfileId = "visual-customization",
            Name = "Visual Customisation",
            Type = ProfileType.VisualCustomization.ToString(),
            Description = "UI themes, colors, and visual customisations only",
            EnabledPackageIds = "[]",
            DisabledPackageIds = "[]",
            CreatedAt = now,
            LastModifiedAt = now,
            IsBuiltIn = true
        };

        _profiles["advanced"] = new PatchProfileEntity
        {
            ProfileId = "advanced",
            Name = "Advanced Modifications",
            Type = ProfileType.Advanced.ToString(),
            Description = "All patch categories including binary modifications and functionality extensions",
            EnabledPackageIds = "[]",
            DisabledPackageIds = "[]",
            CreatedAt = now,
            LastModifiedAt = now,
            IsBuiltIn = true
        };
    }

    public async Task<PatchProfile> CreateProfileAsync(string name, ProfileType type, string? description = null)
    {
        var profileId = GenerateProfileId(name);
        var now = DateTime.UtcNow;

        var entity = new PatchProfileEntity
        {
            ProfileId = profileId,
            Name = name,
            Type = type.ToString(),
            Description = description ?? string.Empty,
            EnabledPackageIds = "[]",
            DisabledPackageIds = "[]",
            CreatedAt = now,
            LastModifiedAt = now,
            IsBuiltIn = false
        };

        _dbContext.PatchProfiles.Add(entity);
        await _dbContext.SaveChangesAsync();

        _profiles[profileId] = entity;

        return MapToProfile(entity);
    }

    public async Task<PatchProfile?> GetProfileAsync(string profileId)
    {
        if (_profiles.TryGetValue(profileId, out var entity))
            return MapToProfile(entity);

        var dbEntity = await _dbContext.PatchProfiles
            .FirstOrDefaultAsync(p => p.ProfileId == profileId);

        if (dbEntity == null)
            return null;

        _profiles[profileId] = dbEntity;
        return MapToProfile(dbEntity);
    }

    public async Task<List<PatchProfile>> ListProfilesAsync()
    {
        var dbProfiles = await _dbContext.PatchProfiles.ToListAsync();
        foreach (var p in dbProfiles)
        {
            if (!_profiles.ContainsKey(p.ProfileId))
                _profiles[p.ProfileId] = p;
        }

        return _profiles.Values.Select(MapToProfile).ToList();
    }

    public async Task<bool> DeleteProfileAsync(string profileId)
    {
        if (!_profiles.ContainsKey(profileId))
            return false;

        var entity = _profiles[profileId];
        if (entity.IsBuiltIn)
            return false;

        _dbContext.PatchProfiles.Remove(entity);
        await _dbContext.SaveChangesAsync();
        _profiles.Remove(profileId);
        return true;
    }

    public async Task<ProfileApplyResult> EnablePackageInProfileAsync(string profileId, string packageId)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (!_profiles.TryGetValue(profileId, out var entity))
        {
            errors.Add($"Profile not found: {profileId}");
            return new ProfileApplyResult(false, profileId, [], [], errors.ToArray(), warnings.ToArray());
        }

        var enabled = ParseStringList(entity.EnabledPackageIds);
        var disabled = ParseStringList(entity.DisabledPackageIds);

        if (enabled.Contains(packageId))
        {
            warnings.Add($"Package already enabled in profile: {packageId}");
            return new ProfileApplyResult(true, profileId, enabled.ToArray(), disabled.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        disabled.Remove(packageId);
        enabled.Add(packageId);

        entity.EnabledPackageIds = JsonSerializer.Serialize(enabled);
        entity.DisabledPackageIds = JsonSerializer.Serialize(disabled);
        entity.LastModifiedAt = DateTime.UtcNow;

        _dbContext.PatchProfiles.Update(entity);
        await _dbContext.SaveChangesAsync();

        return new ProfileApplyResult(true, profileId, enabled.ToArray(), disabled.ToArray(), errors.ToArray(), warnings.ToArray());
    }

    public async Task<ProfileApplyResult> DisablePackageInProfileAsync(string profileId, string packageId)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (!_profiles.TryGetValue(profileId, out var entity))
        {
            errors.Add($"Profile not found: {profileId}");
            return new ProfileApplyResult(false, profileId, [], [], errors.ToArray(), warnings.ToArray());
        }

        var enabled = ParseStringList(entity.EnabledPackageIds);
        var disabled = ParseStringList(entity.DisabledPackageIds);

        if (disabled.Contains(packageId))
        {
            warnings.Add($"Package already disabled in profile: {packageId}");
            return new ProfileApplyResult(true, profileId, enabled.ToArray(), disabled.ToArray(), errors.ToArray(), warnings.ToArray());
        }

        enabled.Remove(packageId);
        disabled.Add(packageId);

        entity.EnabledPackageIds = JsonSerializer.Serialize(enabled);
        entity.DisabledPackageIds = JsonSerializer.Serialize(disabled);
        entity.LastModifiedAt = DateTime.UtcNow;

        _dbContext.PatchProfiles.Update(entity);
        await _dbContext.SaveChangesAsync();

        return new ProfileApplyResult(true, profileId, enabled.ToArray(), disabled.ToArray(), errors.ToArray(), warnings.ToArray());
    }

    public async Task<ProfileApplyResult> ApplyProfileAsync(string profileId)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (!_profiles.TryGetValue(profileId, out var entity))
        {
            errors.Add($"Profile not found: {profileId}");
            return new ProfileApplyResult(false, profileId, [], [], errors.ToArray(), warnings.ToArray());
        }

        var enabled = ParseStringList(entity.EnabledPackageIds);
        var disabled = ParseStringList(entity.DisabledPackageIds);

        warnings.Add($"Profile '{entity.Name}' applied: {enabled.Count} packages enabled, {disabled.Count} disabled");

        return new ProfileApplyResult(true, profileId, enabled.ToArray(), disabled.ToArray(), errors.ToArray(), warnings.ToArray());
    }

    public async Task<List<string>> GetEnabledPackagesAsync(string profileId)
    {
        if (!_profiles.TryGetValue(profileId, out var entity))
            return [];
        return ParseStringList(entity.EnabledPackageIds);
    }

    public async Task<List<string>> GetDisabledPackagesAsync(string profileId)
    {
        if (!_profiles.TryGetValue(profileId, out var entity))
            return [];
        return ParseStringList(entity.DisabledPackageIds);
    }

    public async Task<bool> IsPackageEnabledInProfileAsync(string profileId, string packageId)
    {
        if (!_profiles.TryGetValue(profileId, out var entity))
            return false;
        return ParseStringList(entity.EnabledPackageIds).Contains(packageId);
    }

    private static string GenerateProfileId(string name)
    {
        return name.ToLowerInvariant()
            .Replace(" ", "-")
            .Replace("_", "-")
            .Replace(".", "-");
    }

    private static List<string> ParseStringList(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static PatchProfile MapToProfile(PatchProfileEntity entity)
    {
        return new PatchProfile(
            entity.ProfileId,
            entity.Name,
            Enum.Parse<ProfileType>(entity.Type),
            entity.Description,
            ParseStringList(entity.EnabledPackageIds),
            ParseStringList(entity.DisabledPackageIds),
            entity.CreatedAt,
            entity.LastModifiedAt,
            entity.IsBuiltIn);
    }
}
