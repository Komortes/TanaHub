using System.Net;
using System.Text;
using TanaHub.Application.Queries;
using TanaHub.Domain.Enums;
using TanaHub.Infrastructure.Catalog;

namespace TanaHub.Infrastructure.Tests;

public sealed class MangaDexMediaCatalogServiceTests : IDisposable
{
    private const string Id = "mangadex:99b855a7-93bd-4b05-a948-c66ee1b3d73a";
    private const string Item = """
        {"id":"99b855a7-93bd-4b05-a948-c66ee1b3d73a",
         "attributes":{"title":{"ja-ro":"Hoshi","en":"Star"},"status":"ongoing","year":2024,
                       "originalLanguage":"ja","altTitles":[{"ja":"星"},{"ru":"Звёздочка"},{"fr":"Étoile"},{"en":"STAR"},{"ru":"Звёздочка"}]},
         "relationships":[{"type":"cover_art","attributes":{"fileName":"art.jpg"}}]}
        """;
    private readonly string directory = Path.Combine(Path.GetTempPath(), "TanaHub.Tests", Guid.NewGuid().ToString("N"));
    private string CachePath => Path.Combine(directory, "catalog.json");
    private static readonly MediaSearchQuery Query = new() { Type = MediaType.Manga, SearchText = "Star" };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MangaDex_TitlesRemainAvailableToTheLocalLibraryAfterRestart(bool fromDetails)
    {
        using var client = new HttpClient(new CatalogHandler());
        var catalog = CreateCatalog(client, new OfflineCatalogCache(CachePath));
        if (fromDetails) Assert.True((await catalog.GetByIdAsync(Id)).IsSuccess);
        else Assert.True((await catalog.SearchAsync(Query)).IsSuccess);

        var restarted = new OfflineCatalogCache(CachePath);
        await restarted.LoadAsync();
        Assert.True(restarted.TryGet(Id, out var item));
        Assert.Equal("Star", item.Title.DisplayTitle);
        Assert.Equal("Hoshi", item.Title.Romaji);
        Assert.Equal("星", item.Title.Native);
        Assert.Equal(["Звёздочка", "Étoile"], item.Title.AlternativeTitles);
        Assert.Equal("Звёздочка", item.Title.FindMatch("звёзд"));
        Assert.Equal(2024, item.StartYear);
        Assert.Equal(MediaType.Manga, item.Type);
        Assert.EndsWith("/art.jpg.256.jpg", item.Images.PosterUri?.ToString());
    }

    [Fact]
    public async Task MangaDex_CacheSettingAppliesToBothSearchAndExplicitDetails()
    {
        using var client = new HttpClient(new CatalogHandler());
        var cache = new OfflineCatalogCache(CachePath);
        var catalog = CreateCatalog(client, cache);
        catalog.SetOfflineCacheEnabled(false);
        Assert.True((await catalog.SearchAsync(Query)).IsSuccess);
        catalog.SetSource("AniList");
        Assert.True((await catalog.GetByIdAsync(Id)).IsSuccess);
        Assert.False(cache.TryGet(Id, out _));
        Assert.False(File.Exists(CachePath));

        catalog.SetOfflineCacheEnabled(true);
        Assert.True((await catalog.GetByIdAsync(Id)).IsSuccess);
        Assert.True(cache.TryGet(Id, out _));
    }

    [Fact]
    public async Task MangaDex_AnUnavailableCacheDoesNotHideLiveResults()
    {
        Directory.CreateDirectory(CachePath);
        using var client = new HttpClient(new CatalogHandler());
        var catalog = CreateCatalog(client, new OfflineCatalogCache(CachePath));

        var search = await catalog.SearchAsync(Query);
        Assert.Equal(Id, Assert.Single(search.Value!.Items).Id);
        Assert.Equal(Id, (await catalog.GetByIdAsync(Id)).Value!.Id);
    }

    private static RoutedMediaCatalogService CreateCatalog(HttpClient client, OfflineCatalogCache cache)
    {
        var catalog = new RoutedMediaCatalogService(
            new AniListMediaCatalogService(client, new InMemoryMediaCatalogService([]), cache),
            new MangaDexMediaCatalogService(client, cache));
        catalog.SetSource("MangaDex");
        return catalog;
    }

    private sealed class CatalogHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("api.mangadex.org", request.RequestUri!.Host);
            var data = request.RequestUri.AbsolutePath == "/manga" ? $"[{Item}]" : Item;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($"{{\"data\":{data},\"total\":1}}", Encoding.UTF8, "application/json")
            });
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }
}
