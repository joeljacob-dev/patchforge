using System.Text.Json;

namespace PatchForge.Core.Packaging;

/// <summary>
/// Downloads repository indexes and packages over HTTPS only.
/// </summary>
public sealed class HttpRemoteRepositoryClient(HttpClient httpClient, long maxPackageBytes = 100 * 1024 * 1024)
    : IRemoteRepositoryClient
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public HttpRemoteRepositoryClient() : this(CreateDefaultClient()) { }

    public async Task<RepositoryIndex?> DownloadIndexAsync(string repositoryUrl, string? etag = null)
    {
        if (!TryGetHttpsUri(repositoryUrl, out var uri))
            return null;

        try
        {
            using var response = await httpClient.GetAsync(uri);
            if (!response.IsSuccessStatusCode)
                return null;

            await using var stream = await response.Content.ReadAsStreamAsync();
            return await JsonSerializer.DeserializeAsync<RepositoryIndex>(stream, JsonOptions);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            return null;
        }
    }

    public async Task<byte[]> DownloadPackageAsync(string packageUrl)
    {
        if (!TryGetHttpsUri(packageUrl, out var uri))
            throw new InvalidOperationException($"Refusing to download package from non-HTTPS URL: {packageUrl}");

        using var response = await httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength > maxPackageBytes)
            throw new InvalidOperationException($"Package exceeds the {maxPackageBytes}-byte size limit.");

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk)) > 0)
        {
            if (buffer.Length + read > maxPackageBytes)
                throw new InvalidOperationException($"Package exceeds the {maxPackageBytes}-byte size limit.");
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    private static bool TryGetHttpsUri(string url, out Uri uri) =>
        Uri.TryCreate(url, UriKind.Absolute, out uri!) && uri.Scheme == Uri.UriSchemeHttps;

    private static HttpClient CreateDefaultClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("PatchForge/1.0");
        return client;
    }
}
