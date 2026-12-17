using System.Security.Cryptography;
using PatchForge.Core.Adapters;
using PatchForge.Core.Models;

namespace PatchForge.Core.Adapters;

public class BinaryAdapter : PatchAdapterBase
{
    public override string AdapterId => "binary";
    public override PatchCategory Category => PatchCategory.BinaryModification;

    public override async Task<AdapterResult> ApplyAsync(PatchManifest manifest, InstalledApp targetApp, string installPath)
    {
        var applied = new List<string>();
        var failed = new List<string>();

        if (manifest.Files == null)
            return new AdapterResult(false, [], [], "No files in manifest");

        foreach (var file in manifest.Files)
        {
            var fullPath = Path.Combine(installPath, file.RelativePath);
            try
            {
                if (!File.Exists(fullPath))
                {
                    failed.Add(file.RelativePath);
                    continue;
                }

                var originalHash = await ComputeFileHashAsync(fullPath);
                if (!string.IsNullOrEmpty(file.ExpectedHash) &&
                    !string.Equals(originalHash, file.ExpectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    failed.Add($"{file.RelativePath} (hash mismatch)");
                    continue;
                }

                if (file.Operation == PatchOperation.Patch && file.PatchData != null)
                {
                    var success = await ApplyBinaryPatchAsync(fullPath, file);
                    if (success)
                        applied.Add(file.RelativePath);
                    else
                        failed.Add($"{file.RelativePath} (patch apply failed)");
                }
                else if (file.Operation == PatchOperation.Replace && file.PatchData != null)
                {
                    await File.WriteAllBytesAsync(fullPath, file.PatchData);
                    applied.Add(file.RelativePath);
                }
                else
                {
                    failed.Add($"{file.RelativePath} (unsupported operation or missing patch data)");
                }
            }
            catch (Exception ex)
            {
                failed.Add($"{file.RelativePath} ({ex.Message})");
            }
        }

        return new AdapterResult(failed.Count == 0, applied.ToArray(), failed.ToArray(),
            failed.Count > 0 ? $"Failed: {string.Join(", ", failed)}" : null);
    }

    public override async Task<AdapterResult> RollbackAsync(string patchId, InstalledApp targetApp)
    {
        await Task.CompletedTask;
        return new AdapterResult(true, [], [], "Rollback handled by BackupManager");
    }

    public override async Task<bool> ValidateAsync(PatchManifest manifest, InstalledApp targetApp)
    {
        if (manifest.Files == null) return false;
        await Task.CompletedTask;
        return manifest.Files.All(f =>
            !string.IsNullOrEmpty(f.RelativePath) &&
            (f.Operation != PatchOperation.Patch || (f.PatchData != null && f.PatchData.Length > 0)));
    }

    private async Task<bool> ApplyBinaryPatchAsync(string filePath, PatchFile patchFile)
    {
        try
        {
            var originalBytes = await File.ReadAllBytesAsync(filePath);

            if (!string.IsNullOrEmpty(patchFile.AnchorPattern))
            {
                // Pattern-based binary patch: find anchor, apply patch data at offset
                var anchorBytes = ParseHexPattern(patchFile.AnchorPattern);
                var anchorIndex = FindBytePattern(originalBytes, anchorBytes);
                if (anchorIndex < 0)
                    return false;

                var targetOffset = anchorIndex + patchFile.AnchorOffset;
                if (targetOffset + patchFile.PatchData.Length > originalBytes.Length)
                    return false;

                var patched = new byte[originalBytes.Length];
                Array.Copy(originalBytes, patched, originalBytes.Length);
                Array.Copy(patchFile.PatchData, 0, patched, targetOffset, patchFile.PatchData.Length);
                await File.WriteAllBytesAsync(filePath, patched);
                return true;
            }
            else if (patchFile.PatchData.Length == originalBytes.Length)
            {
                // Same-length replacement
                await File.WriteAllBytesAsync(filePath, patchFile.PatchData);
                return true;
            }
            else
            {
                // Length mismatch - cannot safely patch
                return false;
            }
        }
        catch
        {
            return false;
        }
    }

    private static byte[] ParseHexPattern(string pattern)
    {
        var bytes = new List<byte>();
        var parts = pattern.Split('?');
        foreach (var part in parts)
        {
            if (string.IsNullOrWhiteSpace(part)) continue;
            if (part.Length >= 2)
                bytes.Add(Convert.ToByte(part.Substring(0, 2), 16));
        }
        return bytes.ToArray();
    }

    private static int FindBytePattern(byte[] haystack, byte[] needle)
    {
        for (int i = 0; i <= haystack.Length - needle.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    match = false;
                    break;
                }
            }
            if (match) return i;
        }
        return -1;
    }

    private async Task<string> ComputeFileHashAsync(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = await sha256.ComputeHashAsync(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}