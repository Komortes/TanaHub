using System.Text.Json;
using TanaHub.Application.Services;

namespace TanaHub.Infrastructure.Reading;

internal sealed class KomgaProvider(ProviderHttp http) : IChapterProvider
{
    public async Task<IReadOnlyList<ReadingSource>> SourcesAsync(CancellationToken ct)
    {
        var result = await http.JsonAsync("api/v1/libraries", null, ct);
        return result.Rows(1000).Select(item => new ReadingSource(
            item.Identifier(), item.Text("name", 120) ?? throw ProviderHttp.Incompatible(), null))
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static object Library(string id) => new { libraryId = new { @operator = "is", value = id } };

    public async Task<EditionMatches> SearchAsync(ReadingSource source, string query, int page, CancellationToken ct)
    {
        var result = await http.JsonAsync($"api/v1/series/list?page={page - 1}&size=30",
            new { condition = Library(source.Id), fullTextSearch = query }, ct);
        var matches = result.Field("content").Rows(100)
            .Where(item => item.Identifier("libraryId") == source.Id && item.Field("deleted").ValueKind != JsonValueKind.True)
            .Select(item =>
            {
                var metadata = item.Field("metadata");
                return new EditionMatch(item.Identifier(),
                    metadata.Text("title") ?? item.Text("name") ?? throw ProviderHttp.Incompatible(),
                    metadata.Text("publisher"), metadata.Text("language", 32));
            }).DistinctBy(match => match.Id).ToArray();
        return new(matches, result.Field("last").ValueKind == JsonValueKind.False);
    }

    public async Task<IReadOnlyList<ReadingChapter>> ChaptersAsync(ReadingEdition edition, CancellationToken ct)
    {
        var series = new { seriesId = new { @operator = "is", value = edition.ExternalId } };
        var body = new { condition = new { allOf = new[] { Library(edition.Source.Id), series } } };
        var chapters = new List<ReadingChapter>();
        const int size = 250;
        for (var page = 0; page < ProviderData.MaxChapters / size; page++)
        {
            var result = await http.JsonAsync($"api/v1/books/list?size={size}&page={page}&sort=metadata.numberSort,asc", body, ct);
            foreach (var book in result.Field("content").Rows(size))
            {
                if (book.Identifier("seriesId") != edition.ExternalId || book.Identifier("libraryId") != edition.Source.Id)
                    throw ProviderHttp.Incompatible();
                if (book.Field("deleted").ValueKind == JsonValueKind.True) continue;
                var meta = book.Field("metadata");
                var media = book.Field("media");
                var count = media.Number("pagesCount");
                // Komga's number can be a position in the file list, not the
                // chapter number (a bonus chapter 2.5 can be book 3).
                chapters.Add(new ReadingChapter(book.Identifier(),
                    meta.Text("title", 160) ?? book.Text("name", 160) ?? throw ProviderHttp.Incompatible(),
                    null, meta.Text("releaseDate", 32), count > 0 ? count : null, null));
            }
            if (result.Field("last").ValueKind != JsonValueKind.False)
                return chapters.DistinctBy(chapter => chapter.Id).ToArray();
        }
        throw new ReadingException("This Komga series is too large to list. Choose a smaller edition.");
    }

    public async Task<IReadOnlyList<string>> PagePathsAsync(ReadingEdition edition, ReadingChapter chapter, CancellationToken ct)
    {
        if (!ProviderData.SafeId(chapter.Id)) throw ProviderHttp.Incompatible();
        var path = $"api/v1/books/{chapter.Id}/pages";
        var result = await http.JsonAsync(path, null, ct);
        return result.Rows(ProviderData.MaxPages).Select((row, index) =>
        {
            if (row.Number("number") != index + 1) throw ProviderHttp.Incompatible();
            var convert = row.Text("mediaType") is "image/jpeg" or "image/png" or "image/webp" ? "" : "?convert=jpeg";
            return $"{path}/{index + 1}{convert}";
        }).ToArray();
    }
}
