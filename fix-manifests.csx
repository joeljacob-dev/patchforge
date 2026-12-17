using System.Text.Json;
using System.Text.Json.Serialization;

var options = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    Converters = { new JsonStringEnumConverter() },
    WriteIndented = true
};

var manifestsDir = @"E:\patchforge\samples\manifests";
foreach (var file in Directory.GetFiles(manifestsDir, "*.json"))
{
    var json = await File.ReadAllTextAsync(file);
    var manifest = JsonSerializer.Deserialize<JsonElement>(json);
    
    // Fix category casing - ensure lowercase
    var category = manifest.GetProperty("category").GetString();
    var fixedCategory = category.ToLowerInvariant();
    
    // Build updated manifest with empty hash
    var dict = new Dictionary<string, JsonElement>();
    foreach (var prop in manifest.EnumerateObject())
    {
        dict[prop.Name] = prop.Value;
    }
    
    // Serialize to compute hash
    var canonical = JsonSerializer.Serialize(dict, options);
    using var sha256 = System.Security.Cryptography.SHA256.Create();
    var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(canonical));
    var hashStr = Convert.ToHexString(hash).ToLowerInvariant();
    
    // Set the correct hash by re-serializing with updated hash
    var updatedDict = new Dictionary<string, object>();
    foreach (var kvp in dict)
    {
        if (kvp.Key == "manifestHash")
            updatedDict[kvp.Key] = hashStr;
        else
            updatedDict[kvp.Key] = kvp.Value.ValueKind == JsonValueKind.String ? kvp.Value.GetString()! : kvp.Value;
    }
    
    var finalJson = JsonSerializer.Serialize(updatedDict, options);
    await File.WriteAllTextAsync(file, finalJson);
    Console.WriteLine($"{Path.GetFileName(file)}: {hashStr}");
}
