using System.Buffers.Binary;
using System.Net;
using System.Text;
using TanaHub.Application.Services;
using TanaHub.Infrastructure.Catalog;
using TanaHub.Infrastructure.Reading;

namespace TanaHub.Infrastructure.Tests;

public sealed partial class ReadingServiceTests
{
    [Theory]
    [InlineData("file:///tmp/files")]
    [InlineData("https://staff:private@server.test")]
    [InlineData("https://example.test/reader#root")]
    [InlineData("https://example.test/?token=private")]
    [InlineData("https://example.test/../api")]
    [InlineData("https://example.test/index.min.json")]
    [InlineData("http://server.test")]
    [InlineData("https://169.254.169.254")]
    [InlineData("http://[fe80::1]")]
    [InlineData("http://0.0.0.0")]
    [InlineData("http://239.1.1.1")]
    [InlineData("http://localhost.example.com:4567")]
    public void RejectsUnsupportedServerAddresses(string url)
    {
        Assert.Throws<ReadingException>(() => ProviderHttp.ValidateAddress(url, true));
    }

    [Fact]
    public void PrivateHttpRequiresConsentAndLocalhostSupportsReverseProxyPaths()
    {
        const string address = "http://192.168.10.12:4567";
        Assert.Throws<ReadingException>(() => ProviderHttp.ValidateAddress(address, false));
        Assert.Equal(address + "/", ProviderHttp.ValidateAddress(address, true).AbsoluteUri);
        Assert.Equal("http://localhost:4567/server/", ProviderHttp.ValidateAddress("http://localhost:4567/server", false).AbsoluteUri);
        Assert.Equal("http://[::1]:4567/", ProviderHttp.ValidateAddress("http://[::1]:4567", false).AbsoluteUri);
        Assert.Throws<ReadingException>(() => ProviderHttp.Credentials("Suwayomi", "user", null, null));
        Assert.Throws<ReadingException>(() => ProviderHttp.Credentials("Komga", "user", "pass", "key"));
        Assert.Throws<ReadingException>(() => ProviderHttp.Credentials("Komga", null, null, "line\nbreak"));
    }

    [Fact]
    public async Task DeniedRedirectOfflineAndMalformedResponsesDoNotReplaceAnExistingServer()
    {
        var requestNumber = 0;
        using var client = new HttpClient(new Handler((_, _) => ++requestNumber switch
        {
            1 => Reply(Array.Empty<string>()),
            2 => new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("private") },
            3 => new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://elsewhere.test/") } },
            4 => throw new HttpRequestException("private"),
            5 => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>sign in</html>") },
            _ => throw new InvalidOperationException()
        }));
        var reader = Service(client);
        Assert.Empty(reader.State("local").Servers);
        Assert.False(File.Exists(Path.Combine(directory, "reader.db")));
        async Task<ReadingServer> Connect(string name) =>
            await reader.ConnectAsync("Komga", name, "https://shelf.test", "qa", "private", null, false, default);
        var original = await Connect("Original");
        Assert.Empty(original.Sources);
        foreach (var expected in new[] { "Authentication", "Redirect", "Cannot reach", "Unexpected response" })
        {
            var error = await Assert.ThrowsAsync<ReadingException>(() => Connect("Replacement"));
            Assert.Contains(expected, error.Message);
            Assert.DoesNotContain("private", error.Message);
            Assert.Equal(original.Name, Assert.Single(reader.State(null).Servers).Name);
        }
        Assert.Equal(5, requestNumber);
    }

    [Fact]
    public async Task ProviderRequestsStayWithinConfiguredRootAndRejectOversizeBodies()
    {
        var calls = 0;
        using var client = new HttpClient(new Handler((_, _) =>
        {
            calls++;
            var response = Page();
            response.Content.Headers.ContentLength = ProviderHttp.MaxImageBytes + 1;
            return response;
        }));
        var http = new ProviderHttp(client, new Uri("https://reader.example/sub/"));
        foreach (var path in new[] { "../elsewhere", "/api/other", "https://different.example/image", "//different.example/book" })
            await Assert.ThrowsAsync<ReadingException>(() => http.ImageAsync(path, default));
        Assert.Equal(0, calls);
        var error = await Assert.ThrowsAsync<ReadingException>(() => http.ImageAsync("api/v1/test", default));
        Assert.Contains("16 MB", error.Message);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void ImageLimitsRejectTextAndExcessiveDimensions()
    {
        PageImage.Validate(Image);
        Assert.Throws<ReadingException>(() => PageImage.Validate("<svg xmlns='http://www.w3.org/2000/svg'></svg>"u8));
        var oversized = Image.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(oversized.AsSpan(16), 8000);
        BinaryPrimitives.WriteInt32BigEndian(oversized.AsSpan(20), 9000);
        Assert.Throws<ReadingException>(() => PageImage.Validate(oversized));
        Assert.Throws<ReadingException>(() => PageImage.Validate([0xff, 0xd8, 0xff, 0xe0]));
    }

    [Fact]
    public async Task PublicMangaDexLinkResolvesAnIdAndCreditsGroupsWithoutReadingPagesOrSendingSecrets()
    {
        const string titleId = "11223344-5566-7788-9900-aabbccddeeff";
        const string chapterId = "22334455-6677-8899-0011-bbccddeeffaa";
        var hits = 0;
        using var client = new HttpClient(new Handler((request, _) =>
        {
            hits++;
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("api.mangadex.org", request.RequestUri!.Host);
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("X-API-Key"));
            Assert.DoesNotContain("private", request.RequestUri.Query);
            if (request.RequestUri.AbsolutePath == "/manga/" + titleId)
                return Reply(new
                {
                    data = new
                    {
                        id = titleId,
                        attributes = new
                        {
                            title = new { en = "Stars" },
                            contentRating = "safe",
                            availableTranslatedLanguages = new[] { "ru", "en", "en" }
                        }
                    }
                });
            Assert.Equal($"/manga/{titleId}/feed", request.RequestUri.AbsolutePath);
            Assert.Contains("translatedLanguage[]=ru", request.RequestUri.Query);
            var group = new { type = "scanlation_group", attributes = new { name = "Test team" } };
            return Reply(new
            {
                total = 3,
                data = new[]
            {
                new { id = chapterId, attributes = new { chapter = "1.5", title = "Extra", translatedLanguage = "ru", isUnavailable = false }, relationships = new[] { group } },
                new { id = Guid.NewGuid().ToString(), attributes = new { chapter = "2", title = "Removed", translatedLanguage = "ru", isUnavailable = true }, relationships = new[] { group } },
                new { id = Guid.NewGuid().ToString(), attributes = new { chapter = "3", title = "Different", translatedLanguage = "fr", isUnavailable = false }, relationships = new[] { group } }
            }
            });
        }));
        var reader = Service(client);
        await Assert.ThrowsAsync<ReadingException>(() => reader.ConnectAsync("MangaDex", "", "https://different.example", null, null, null, false, default));
        var server = await reader.ConnectAsync("MangaDex", "", "https://api.mangadex.org", null, null, null, false, default);
        await Assert.ThrowsAsync<ReadingException>(() => reader.SearchAsync(server.Id, "catalog", "https://different.example/title/" + titleId, 1, default));
        var result = await reader.SearchAsync(server.Id, "catalog", "https://mangadex.org/title/" + titleId + "/slug?lang=private", 1, default);
        var match = Assert.Single(result.Items);
        Assert.Equal(["en", "ru"], match.Translations);
        var list = await reader.LinkAsync("anilist:1", server.Id, "ru", match.Id, match.Title, default);
        var chapter = Assert.Single(list.Items);
        Assert.Equal("Test team", chapter.Group);
        Assert.Equal("Chapter 1.5 · Extra", chapter.Label);
        await Assert.ThrowsAsync<ReadingException>(() => reader.OpenAsync(list.Edition.Id, chapterId, default));
        Assert.Equal(2, hits);
    }

    [Fact]
    public async Task MacFeedPermissionIsRestrictedToPublicMangaMetadata()
    {
        using var client = new HttpClient(new MangaDexCurlHandler((start, _) =>
        {
            Assert.Contains("--disable", start.ArgumentList);
            Assert.DoesNotContain("--location", start.ArgumentList);
            return Task.FromResult(new MangaDexCurlHandler.ProcessResult(0, Encoding.UTF8.GetBytes("{}\n200")));
        }, allowChapterFeed: true));
        using var result = await client.GetAsync("https://api.mangadex.org/manga/12345678-9876-1234-1234-112233445566/feed?limit=1");
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://api.mangadex.org/manga/not-an-id/feed"));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://api.mangadex.org/at-home/server/12345678-9876-1234-1234-112233445566"));
    }

    [Fact]
    public async Task WatchLinksKeepEpisodeTitlesAndStreamingSitesOnly()
    {
        using var client = new HttpClient(new Handler((request, body) =>
        {
            Assert.Equal("https://graphql.anilist.co/", request.RequestUri!.AbsoluteUri);
            Assert.Contains("type: ANIME", body);
            return Reply(new
            {
                data = new
                {
                    Media = new
                    {
                        id = 42,
                        streamingEpisodes = new[]
                {
                    new { site = "Show", title = "Episode 2", url = "http://stream.test/2" },
                    new { site = "Duplicate", title = "Episode 2", url = "https://stream.test/2" },
                    new { site = "Local", title = "Bad", url = "http://localhost/test" },
                    new { site = "Script", title = "Bad", url = "javascript:void(0)" }
                },
                        externalLinks = new[]
                {
                    new { type = "SOCIAL", site = "Other", url = "https://social.test/" },
                    new { type = "STREAMING", site = "Show", url = "https://stream.test/series" },
                    new { type = "STREAMING", site = "Unsupported", url = "https://qa:secret@stream.test/" }
                }
                    }
                }
            });
        }));
        var service = new AniListWatchLinks(client);
        await Assert.ThrowsAsync<ReadingException>(() => service.LinksAsync("mangadex:42", default));
        var links = await service.LinksAsync("anilist:42", default);
        Assert.Equal("https://stream.test/2", Assert.Single(links.Episodes).Url);
        Assert.Equal("Episode 2", links.Episodes[0].Title);
        Assert.Equal("Show", Assert.Single(links.Services).Site);
    }
}
