using System.Text.Json;
using System.Text.Json.Serialization;
using PatchForge.Core.Models;

var options = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    Converters = { new JsonStringEnumConverter() }
};

var manifestsDir = @"E:\patchforge\samples\manifests";
foreach (var file in Directory.GetFiles(manifestsDir, "*.json"))
{
    var json = await File.ReadAllTextAsync(file);
    var manifest = JsonSerializer.Deserialize<PatchManifest>(json, options);
    
    if (manifest == null)
    {
        Console.WriteLine($"Failed to deserialize: {file}");
        continue;
    }
    
    // Compute hash with empty hash field
    var fixedManifest = manifest with { ManifestHash = "" };
    var canonical = JsonSerializer.Serialize(fixedManifest, options);
    using var sha256 = System.Security.Cryptography.SHA256.Create();
    var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(canonical));
    var hashStr = Convert.ToHexString(hash).ToLowerInvariant();
    
    // Write with correct hash
    var finalManifest = fixedManifest with { ManifestHash = hashStr };
    var finalJson = JsonSerializer.Serialize(finalManifest, options);
    await File.WriteAllTextAsync(file, finalJson);
    Console.WriteLine($"{Path.GetFileName(file)}: {hashStr}");
}
