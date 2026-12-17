using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using PatchForge.Core.Models;

namespace PatchForge.Core.Services;

public interface IManifestValidator
{
    Task<ValidationResult> ValidateAsync(string manifestJson);
    Task<ValidationResult> ValidateFileAsync(string filePath);
    string ComputeManifestHash(PatchManifest manifest);
}

public record ValidationResult(
    bool IsValid,
    List<string> Errors,
    List<string> Warnings,
    PatchManifest? Manifest);

public class ManifestValidator : IManifestValidator
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<ValidationResult> ValidateAsync(string manifestJson)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        PatchManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<PatchManifest>(manifestJson, _jsonOptions);
        }
        catch (JsonException ex)
        {
            errors.Add($"Invalid JSON: {ex.Message}");
            return new ValidationResult(false, errors, warnings, null);
        }

        if (manifest == null)
        {
            errors.Add("Manifest deserialized to null");
            return new ValidationResult(false, errors, warnings, null);
        }

        ValidateRequiredFields(manifest, errors);
        ValidateVersionFormat(manifest, errors);
        ValidateTargetApp(manifest, errors);
        ValidateFiles(manifest, errors, warnings);
        ValidateHooks(manifest, errors, warnings);
        ValidateDependencies(manifest, warnings);
        ValidateConfigSchema(manifest, warnings);

        var computedHash = ComputeManifestHash(manifest);
        if (!string.Equals(computedHash, manifest.ManifestHash, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add($"Manifest hash mismatch. Expected: {manifest.ManifestHash}, Computed: {computedHash}");
        }

        return new ValidationResult(errors.Count == 0, errors, warnings, manifest);
    }

    public async Task<ValidationResult> ValidateFileAsync(string filePath)
    {
        if (!File.Exists(filePath))
            return new ValidationResult(false, [$"File not found: {filePath}"], [], null);

        var json = await File.ReadAllTextAsync(filePath);
        return await ValidateAsync(json);
    }

    private void ValidateRequiredFields(PatchManifest manifest, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(manifest.Id)) errors.Add("Missing required field: Id");
        if (string.IsNullOrWhiteSpace(manifest.Name)) errors.Add("Missing required field: Name");
        if (string.IsNullOrWhiteSpace(manifest.Version)) errors.Add("Missing required field: Version");
        if (string.IsNullOrWhiteSpace(manifest.TargetAppId)) errors.Add("Missing required field: TargetAppId");
        if (string.IsNullOrWhiteSpace(manifest.TargetAppName)) errors.Add("Missing required field: TargetAppName");
        if (string.IsNullOrWhiteSpace(manifest.ManifestHash)) errors.Add("Missing required field: ManifestHash");
    }

    private void ValidateVersionFormat(PatchManifest manifest, List<string> errors)
    {
        if (!Version.TryParse(manifest.Version, out _))
            errors.Add($"Invalid version format: {manifest.Version}");

        if (!Version.TryParse(manifest.MinTargetVersion, out _))
            errors.Add($"Invalid MinTargetVersion format: {manifest.MinTargetVersion}");

        if (!Version.TryParse(manifest.MaxTargetVersion, out _))
            errors.Add($"Invalid MaxTargetVersion format: {manifest.MaxTargetVersion}");
    }

    private void ValidateTargetApp(PatchManifest manifest, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(manifest.MinTargetVersion))
            errors.Add("MinTargetVersion is required");

        if (string.IsNullOrWhiteSpace(manifest.MaxTargetVersion))
            errors.Add("MaxTargetVersion is required");
    }

    private void ValidateFiles(PatchManifest manifest, List<string> errors, List<string> warnings)
    {
        if (manifest.Files == null || manifest.Files.Length == 0)
        {
            warnings.Add("No files declared in manifest");
            return;
        }

        foreach (var file in manifest.Files)
        {
            if (string.IsNullOrWhiteSpace(file.RelativePath))
                errors.Add("File entry missing RelativePath");

            if (file.Operation == PatchOperation.Patch && (file.PatchData == null || file.PatchData.Length == 0))
                errors.Add($"Patch operation requires PatchData for file: {file.RelativePath}");

            if (file.Operation == PatchOperation.Replace && string.IsNullOrWhiteSpace(file.ExpectedHash))
                warnings.Add($"Replace operation should have ExpectedHash for verification: {file.RelativePath}");
        }
    }

    private void ValidateHooks(PatchManifest manifest, List<string> errors, List<string> warnings)
    {
        if (manifest.Hooks == null || manifest.Hooks.Length == 0) return;

        foreach (var hook in manifest.Hooks)
        {
            if (string.IsNullOrWhiteSpace(hook.TargetModule))
                errors.Add("Hook missing TargetModule");

            if (string.IsNullOrWhiteSpace(hook.TargetFunction))
                errors.Add("Hook missing TargetFunction");

            if (hook.DetourBytes == null || hook.DetourBytes.Length == 0)
                warnings.Add($"Hook for {hook.TargetFunction} has no detour bytes");
        }
    }

    private void ValidateDependencies(PatchManifest manifest, List<string> warnings)
    {
        if (manifest.Dependencies == null || manifest.Dependencies.Length == 0) return;

        var seen = new HashSet<string>();
        foreach (var dep in manifest.Dependencies)
        {
            if (!seen.Add(dep))
                warnings.Add($"Duplicate dependency: {dep}");
        }
    }

    private void ValidateConfigSchema(PatchManifest manifest, List<string> warnings)
    {
        if (manifest.ConfigSchema == null) return;

        if (string.IsNullOrWhiteSpace(manifest.ConfigSchema.Type))
            warnings.Add("ConfigSchema missing Type");
    }

    public string ComputeManifestHash(PatchManifest manifest)
    {
        var hashableManifest = manifest with { ManifestHash = string.Empty };
        var json = JsonSerializer.Serialize(hashableManifest, _jsonOptions);
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}