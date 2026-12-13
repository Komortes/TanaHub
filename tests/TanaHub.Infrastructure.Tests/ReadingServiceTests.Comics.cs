using System.IO.Compression;
using System.Text;
using System.Text.Json;
using TanaHub.Application.Services;
using TanaHub.Infrastructure.Reading;

namespace TanaHub.Infrastructure.Tests;

public sealed partial class ReadingServiceTests
{
    private string Comic(string name, params (string Name, byte[] Data)[] files)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var file in files)
        {
            using var entry = archive.CreateEntry(file.Name).Open();
            entry.Write(file.Data);
        }
        return path;
    }

    [Fact]
    public async Task LocalComicUsesNumericOrderAndKeepsNoFileNameInTheProfile()
    {
        var path = Comic("Personal-Zine.CBZ", ("__MACOSX/._001.jpg", Image), ("book/.cover.jpg", Image),
            ("book/part 10.PNG", [.. Image, 10]), ("book/part 2.png", [.. Image, 2]), ("ComicInfo.xml", [1]));
        using var client = new HttpClient(new Handler((_, _) => throw new InvalidOperationException("Unexpected network request")));
        var settings = new ReaderView("spread", 100, true, false, false);
        using var reader = Service(client);
        var opened = await reader.OpenComicAsync(path, default);
        Assert.Equal("Personal-Zine", opened.Title);
        Assert.Null(opened.Bookmark);
        Assert.Equal(2, opened.Session.PageCount);
        Assert.DoesNotContain(directory, JsonSerializer.Serialize(opened));
        var ticket = opened.Session.Ticket;
        Assert.Throws<ReadingException>(() => reader.Bookmark(ticket, 2));
        Assert.Equal(2, (await reader.PageAsync(ticket, 1, default))[^1]);
        Assert.Equal(10, (await reader.PageAsync(ticket, 2, default))[^1]);
        await Assert.ThrowsAsync<ReadingException>(() => reader.PageAsync(ticket, 3, default));
        var bookmark = reader.Bookmark(ticket, 2, 0, settings);
        reader.Close(ticket);
        Assert.Throws<ReadingException>(() => reader.Bookmark(ticket, 1));
        var renamed = Path.Combine(directory, "Переименовано.cbz");
        File.Move(path, renamed);
        using var afterRestart = Service(client);
        var restored = await afterRestart.OpenComicAsync(renamed, default);
        Assert.Equal(bookmark, restored.Bookmark);
        Assert.Equal("Переименовано", restored.Title);
        var different = await afterRestart.OpenComicAsync(Comic("Other.cbz", ("same.png", Image)), default);
        Assert.Null(different.Bookmark);
        afterRestart.Close(restored.Session.Ticket);
        await Assert.ThrowsAsync<ReadingException>(() => afterRestart.PageAsync(restored.Session.Ticket, 1, default));
        Assert.Equal(Image, await afterRestart.PageAsync(different.Session.Ticket, 1, default));
        Assert.Empty(afterRestart.State(null).Servers);
        Assert.False(File.Exists(Path.Combine(directory, "library.db")));
        var db = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(Path.Combine(directory, "reader.db")));
        Assert.DoesNotContain("Personal-Zine", db);
        Assert.DoesNotContain(directory, db);
        Assert.DoesNotContain("Переименовано", db);
    }

    [Fact]
    public async Task InvalidBooksCannotInvalidateTheActiveSessionOrExtractFiles()
    {
        using var client = new HttpClient(new Handler((_, _) => throw new InvalidOperationException()));
        using var reader = Service(client);
        var path = Comic("Good.cbz", ("folder/page.jpg", Image));
        var current = await reader.OpenComicAsync(path, default);
        var empty = Comic("Empty.cbz", ("META-INF/description.xml", [1]), ("../file.jpg", Image));
        var zip = Comic("Other.zip", ("real.jpg", Image));
        var broken = Path.Combine(directory, "Corrupt.cbz");
        await File.WriteAllBytesAsync(broken, new byte[250]);
        foreach (var invalid in new[] { empty, zip, broken, "relative.cbz", Path.Combine(directory, "missing.cbz") })
        {
            var error = await Assert.ThrowsAsync<ReadingException>(() => reader.OpenComicAsync(invalid, default));
            Assert.DoesNotContain(directory, error.Message);
        }
        Assert.Equal(Image, await reader.PageAsync(current.Session.Ticket, 1, default));
        Assert.Empty(Directory.GetDirectories(directory));
    }

    [Fact]
    public async Task EachComicPageIsBoundedAndValidatedBeforeItCanBeBookmarked()
    {
        using var client = new HttpClient(new Handler((_, _) => throw new InvalidOperationException()));
        using var reader = Service(client);
        var path = Comic("Pages.cbz", ("1.jpg", []), ("2.png", "<html>not an image</html>"u8.ToArray()),
            ("3.webp", new byte[ProviderHttp.MaxImageBytes + 1]), ("4.jpg", Image));
        var opened = await reader.OpenComicAsync(path, default);
        var ticket = opened.Session.Ticket;
        for (var n = 1; n <= 3; n++)
        {
            await Assert.ThrowsAsync<ReadingException>(() => reader.PageAsync(ticket, n, default));
            Assert.Throws<ReadingException>(() => reader.Bookmark(ticket, n));
        }
        Assert.Equal(Image, await reader.PageAsync(ticket, 4, default));
        Assert.Equal(4, reader.Bookmark(ticket, 4).Page);
    }

    [Fact]
    public async Task ComicIndexIsCheckedBeforeReadingEntries()
    {
        using var client = new HttpClient(new Handler((_, _) => throw new InvalidOperationException()));
        using var reader = Service(client);
        var path = Comic("Large.cbz", Enumerable.Range(1, 2501).Select(n => ($"{n}.png", Image)).ToArray());
        var error = await Assert.ThrowsAsync<ReadingException>(() => reader.OpenComicAsync(path, default));
        Assert.Contains("2,500", error.Message);
        var largeIndex = Comic("Index.cbz", Enumerable.Range(1, 5001).Select(n => ($"{n}.txt", Array.Empty<byte>())).ToArray());
        await Assert.ThrowsAsync<ReadingException>(() => reader.OpenComicAsync(largeIndex, default));
    }

    [Fact]
    public async Task CancellingAComicReleasesTheFileAndDoesNotSaveAPosition()
    {
        var path = Comic("Cancelled.cbz", ("10.png", Image));
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update)) zip.Comment = "Archive comment";
        using var client = new HttpClient(new Handler((_, _) => throw new InvalidOperationException()));
        using var reader = Service(client);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.OpenComicAsync(path, new CancellationToken(true)));
        using (var check = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) Assert.True(check.CanRead);
        var reopened = await reader.OpenComicAsync(path, default);
        Assert.Null(reopened.Bookmark);
        Assert.Equal(Image, await reader.PageAsync(reopened.Session.Ticket, 1, default));
    }

    [Fact]
    public void LocalComicBookmarksKeepTheLastHundredDistinctBooks()
    {
        var store = new ReadingStore(directory);
        var mark = new ReadingBookmark("cbz", "Local comic", 1, 10, DateTimeOffset.UtcNow);
        for (var n = 0; n < 100; n++) store.SaveLocalBookmark($"book-{n}", mark);
        store.SaveLocalBookmark("book-0", mark with { Page = 2 });
        store.SaveLocalBookmark("book-100", mark);
        Assert.Equal(2, store.LocalBookmark("book-0")!.Page);
        Assert.Null(store.LocalBookmark("book-1"));
        Assert.Equal(mark, store.LocalBookmark("book-2"));
        Assert.Equal(mark, store.LocalBookmark("book-100"));
    }
}
