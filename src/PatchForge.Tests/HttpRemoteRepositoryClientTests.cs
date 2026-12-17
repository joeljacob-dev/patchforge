using System.Net;
using System.Text;
using PatchForge.Core.Packaging;

namespace PatchForge.Tests;

public class HttpRemoteRepositoryClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(respond(request));
        }
    }

    private const string IndexJson = """
        {
          "repositoryId": "community",
          "name": "Community Patches",
          "description": "Test repo",
          "author": "tester",
          "url": "https://example.com/index.json",
          "indexVersion": "1",
          "packages": [],
          "lastUpdated": "2026-01-01T00:00:00Z"
        }
        """;

    private static HttpResponseMessage Ok(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task DownloadIndexAsync_ParsesCamelCaseIndex()
    {
        var client = new HttpRemoteRepositoryClient(new HttpClient(new StubHandler(_ => Ok(IndexJson))));

        var index = await client.DownloadIndexAsync("https://example.com/index.json");

        Assert.NotNull(index);
        Assert.Equal("community", index.RepositoryId);
        Assert.Equal("Community Patches", index.Name);
        Assert.Empty(index.Packages);
    }

    [Fact]
    public async Task DownloadIndexAsync_ReturnsNullOnHttpError()
    {
        var client = new HttpRemoteRepositoryClient(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound))));

        Assert.Null(await client.DownloadIndexAsync("https://example.com/index.json"));
    }

    [Fact]
    public async Task DownloadIndexAsync_ReturnsNullOnMalformedJson()
    {
        var client = new HttpRemoteRepositoryClient(new HttpClient(new StubHandler(_ => Ok("{not json"))));

        Assert.Null(await client.DownloadIndexAsync("https://example.com/index.json"));
    }

    [Theory]
    [InlineData("http://example.com/index.json")]
    [InlineData("file:///C:/index.json")]
    [InlineData("not a url")]
    public async Task RejectsNonHttpsUrlsWithoutSendingRequest(string url)
    {
        var handler = new StubHandler(_ => Ok(IndexJson));
        var client = new HttpRemoteRepositoryClient(new HttpClient(handler));

        Assert.Null(await client.DownloadIndexAsync(url));
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.DownloadPackageAsync(url));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task DownloadPackageAsync_ReturnsBytes()
    {
        byte[] payload = [1, 2, 3, 4];
        var client = new HttpRemoteRepositoryClient(new HttpClient(new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) })));

        Assert.Equal(payload, await client.DownloadPackageAsync("https://example.com/p.pfpkg"));
    }

    [Fact]
    public async Task DownloadPackageAsync_RejectsOversizedPackages()
    {
        var client = new HttpRemoteRepositoryClient(
            new HttpClient(new StubHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[2048]) })),
            maxPackageBytes: 1024);

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.DownloadPackageAsync("https://example.com/p.pfpkg"));
    }
}
