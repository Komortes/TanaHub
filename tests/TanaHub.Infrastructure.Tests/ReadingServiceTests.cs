using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using TanaHub.Application.Services;
using TanaHub.Infrastructure.Reading;

namespace TanaHub.Infrastructure.Tests;

public sealed partial class ReadingServiceTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "TanaHub.Tests", Guid.NewGuid().ToString("N"));
    private static readonly byte[] Image = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }

    private ReadingService Service(HttpClient client) => new(new ReadingStore(directory), client, client);

    private static HttpResponseMessage Reply(object data) => new(HttpStatusCode.OK) { Content = JsonContent.Create(data, options: JsonSerializerOptions.Default) };
    private static HttpResponseMessage Page() => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Image) };

    [Fact]
    public void EarlierBookmarksDefaultToTheTopAndKeepTheChapterId()
    {
        const string previous = """
            {"ChapterId":"cb-1","Label":"Prologue","Page":5,"PageCount":12,"SavedAt":"2026-12-01T00:00:00Z"}
            """;
        var saved = JsonSerializer.Deserialize<ReadingBookmark>(previous)!;
        Assert.Equal("cb-1", saved.ChapterId);
        Assert.Equal(5, saved.Page);
        Assert.Equal(0, saved.Offset);
        Assert.Null(saved.View);
    }

    private sealed class Handler(Func<HttpRequestMessage, string, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(ct);
            return respond(request, body);
        }
    }

    [Fact]
    public async Task SuwayomiLinksTheSelectedTranslationAndKeepsLoadedPageIndependentOfProgress()
    {
        var requests = 0;
        var badPath = false;
        using var client = new HttpClient(new Handler((request, body) =>
        {
            requests++;
            Assert.StartsWith("https://shelf.example/sub/", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
            if (request.Method == HttpMethod.Get)
            {
                Assert.Equal("/sub/api/v1/manga/31/chapter/4/page/1", request.RequestUri.AbsolutePath);
                return Page();
            }
            Assert.Equal("/sub/api/graphql", request.RequestUri.AbsolutePath);
            using var json = JsonDocument.Parse(body);
            var input = json.RootElement.GetProperty("variables").GetProperty("input");
            if (body.Contains("fetchSourceManga"))
            {
                Assert.Equal("-37", input.GetProperty("source").GetString());
                Assert.Equal(2, input.GetProperty("page").GetInt32());
                Assert.Equal("夜行", input.GetProperty("query").GetString());
                return Reply(new
                {
                    data = new
                    {
                        fetchSourceManga = new
                        {
                            hasNextPage = true,
                            mangas = new[] { new { id = 31, title = "Night", sourceId = "-37", author = "Author" } }
                        }
                    }
                });
            }
            if (body.Contains("fetchMangaAndChapters"))
            {
                Assert.Equal(31, input.GetProperty("id").GetInt32());
                return Reply(new
                {
                    data = new
                    {
                        fetchMangaAndChapters = new
                        {
                            manga = new { id = 31, sourceId = "-37" },
                            chapters = new[]
                    {
                        new { id = 92, name = "Extra", chapterNumber = 2.5, scanlator = "B", sourceOrder = 4, pageCount = -1 },
                        new { id = 91, name = "Extra", chapterNumber = 2.5, scanlator = "A", sourceOrder = 3, pageCount = 6 }
                    }
                        }
                    }
                });
            }
            if (body.Contains("fetchChapterPages"))
            {
                Assert.Equal(92, input.GetProperty("chapterId").GetInt32());
                return Reply(new
                {
                    data = new
                    {
                        fetchChapterPages = new
                        {
                            chapter = new { id = 92, mangaId = 31 },
                            pages = new[] { badPath ? "https://other.example/0" : "/api/v1/manga/31/chapter/4/page/0", "/api/v1/manga/31/chapter/4/page/1" }
                        }
                    }
                });
            }
            return Reply(new { data = new { sources = new { nodes = new[] { new { id = "-37", name = "Local", lang = "ru" } } } } });
        }));
        var reader = Service(client);
        var server = await reader.ConnectAsync("Suwayomi", "Books", "https://shelf.example/sub", "user", "private-password", null, false, default);
        var source = Assert.Single(server.Sources);
        var matches = await reader.SearchAsync(server.Id, source.Id, "夜行", 2, default);
        Assert.True(matches.HasNextPage);
        var match = Assert.Single(matches.Items);
        var list = await reader.LinkAsync("anilist:1", server.Id, source.Id, match.Id, match.Title, default);
        Assert.Equal(["A", "B"], list.Items.Select(item => item.Group));
        Assert.Equal("2.5", list.Items[1].Number);
        Assert.Null(list.Items[1].PageCount);
        var id = list.Edition.Id;
        await Assert.ThrowsAsync<ReadingException>(() => reader.OpenAsync(id, "not-a-chapter", default));
        badPath = true;
        await Assert.ThrowsAsync<ReadingException>(() => reader.OpenAsync(id, "92", default));
        badPath = false;
        var session = await reader.OpenAsync(id, "92", default);
        Assert.Throws<ReadingException>(() => reader.Bookmark(session.Ticket, 2));
        await Assert.ThrowsAsync<ReadingException>(() => reader.PageAsync(session.Ticket, 3, default));
        Assert.Equal(Image, await reader.PageAsync(session.Ticket, 2, default));
        Assert.Null(Assert.Single(reader.State("anilist:1").Editions).Bookmark);
        var view = new ReaderView("scroll", 125, false, true, true);
        var mark = reader.Bookmark(session.Ticket, 2, 5412, view);
        Assert.Equal("92", mark.ChapterId);
        Assert.Equal(5412, mark.Offset);
        Assert.Equal(view, mark.View);
        Assert.Throws<ReadingException>(() => reader.Bookmark(session.Ticket, 2, -1, view));
        Assert.Throws<ReadingException>(() => reader.Bookmark(session.Ticket, 2, 10001, view));
        Assert.Throws<ReadingException>(() => reader.Bookmark(session.Ticket, 2, 0, view with { Zoom = 210 }));
        Assert.Throws<ReadingException>(() => reader.Bookmark(session.Ticket, 2, 0, view with { Zoom = 54 }));
        Assert.Throws<ReadingException>(() => reader.Bookmark(session.Ticket, 2, 0, view with { Layout = "other" }));
        reader.Close(session.Ticket);
        await Assert.ThrowsAsync<ReadingException>(() => reader.PageAsync(session.Ticket, 2, default));

        var previous = requests;
        reader = Service(client);
        var restored = reader.State("ANILIST:1");
        Assert.Equal(previous, requests);
        Assert.Equal(mark, Assert.Single(restored.Editions).Bookmark);
        Assert.Empty(reader.State("anilist:2").Editions);
        Assert.DoesNotContain("private-password", JsonSerializer.Serialize(restored));
        var onDisk = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(Path.Combine(directory, "reader.db")));
        Assert.DoesNotContain("private-password", onDisk);
        Assert.DoesNotContain(Convert.ToBase64String("user:private-password"u8), onDisk);
        Assert.False(File.Exists(Path.Combine(directory, "library.db")));

        var same = await reader.ConnectAsync("Suwayomi", "Updated", "https://shelf.example/sub/", "user", "new", null, false, default);
        Assert.Equal(server.Id, same.Id);
        var reselected = await reader.LinkAsync("ANILIST:1", server.Id, source.Id, match.Id, "Updated title", default);
        Assert.Equal(id, reselected.Edition.Id);
        Assert.Equal(mark, reselected.Edition.Bookmark);
        Assert.Equal("Updated title", Assert.Single(reader.State("anilist:1").Editions).Title);
        var reopened = await reader.OpenAsync(id, "92", default);
        reader.Disconnect(server.Id);
        Assert.Empty(reader.State("anilist:1").Editions);
        Assert.Empty(reader.State(null).Servers);
        await Assert.ThrowsAsync<ReadingException>(() => reader.PageAsync(reopened.Ticket, 2, default));
    }

    [Fact]
    public async Task KomgaUsesKeyAndOpaqueIdsWithOneBasedPageNumbersAndScopedBooks()
    {
        var calls = 0;
        using var client = new HttpClient(new Handler((request, body) =>
        {
            calls++;
            Assert.Null(request.Headers.Authorization);
            Assert.Equal("keyValue", request.Headers.GetValues("X-API-Key").Single());
            switch (request.RequestUri!.AbsolutePath)
            {
                case "/api/v1/libraries":
                    return Reply(new[] { new { id = "Lib", name = "Comic books" } });
                case "/api/v1/series/list":
                    Assert.Contains("page=0", request.RequestUri.Query);
                    Assert.Contains("\"libraryId\":{\"operator\":\"is\",\"value\":\"Lib\"}", body);
                    return Reply(new { content = new[] { new { id = "TitleB", libraryId = "Lib", metadata = new { title = "Train" } } }, last = true });
                case "/api/v1/books/list":
                    Assert.Contains("\"seriesId\":{\"operator\":\"is\",\"value\":\"TitleB\"}", body);
                    return Reply(new { content = new[] { new { id = "aB-3", seriesId = "TitleB", libraryId = "Lib", metadata = new { title = "Chapter 2.5", number = "3" }, media = new { pagesCount = 2 } } }, last = true });
                case "/api/v1/books/aB-3/pages":
                    return Reply(new[] { new { number = 1, mediaType = "image/png" }, new { number = 2, mediaType = "image/avif" } });
                case "/api/v1/books/aB-3/pages/1":
                    Assert.Empty(request.RequestUri.Query);
                    return Page();
                case "/api/v1/books/aB-3/pages/2":
                    Assert.Equal("?convert=jpeg", request.RequestUri.Query);
                    return Page();
                default: throw new InvalidOperationException(request.RequestUri.AbsoluteUri);
            }
        }));
        var reader = Service(client);
        var server = await reader.ConnectAsync("Komga", "Shelf", "https://komga.example", null, null, "keyValue", false, default);
        await Assert.ThrowsAsync<ReadingException>(() => reader.SearchAsync(server.Id, "lib", "train", 1, default));
        var match = Assert.Single((await reader.SearchAsync(server.Id, "Lib", "train", 1, default)).Items);
        var list = await reader.LinkAsync("mal:2", server.Id, "Lib", match.Id, match.Title, default);
        var chapter = Assert.Single(list.Items);
        Assert.Equal("Chapter 2.5", chapter.Label);
        Assert.Null(chapter.Number);
        var session = await reader.OpenAsync(list.Edition.Id, chapter.Id, default);
        await reader.PageAsync(session.Ticket, 1, default);
        await reader.PageAsync(session.Ticket, 2, default);
        reader.Bookmark(session.Ticket, 2);
        reader.Unlink(list.Edition.Id);
        Assert.Single(reader.State(null).Servers);
        Assert.Empty(reader.State("mal:2").Editions);
        Assert.Throws<ReadingException>(() => reader.Bookmark(session.Ticket, 1));
        Assert.Equal(6, calls);
    }
}
