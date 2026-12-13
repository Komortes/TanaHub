using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TanaHub.Application.Services;

namespace TanaHub.Infrastructure.Reading;

internal sealed partial class SuwayomiProvider(ProviderHttp http) : IChapterProvider
{
    private async Task<JsonElement> QueryAsync(string query, string field, object? input, CancellationToken ct)
    {
        var result = await http.JsonAsync("api/graphql", new { query, variables = new { input } }, ct);
        if (result.Field("errors") is { ValueKind: JsonValueKind.Array } errors && errors.GetArrayLength() > 0)
            throw new ReadingException("Suwayomi could not finish this request. Check the source in its WebUI and the server version.");
        var payload = result.Field("data").Field(field);
        return payload.ValueKind == JsonValueKind.Object ? payload : throw ProviderHttp.Incompatible();
    }

    public async Task<IReadOnlyList<ReadingSource>> SourcesAsync(CancellationToken ct)
    {
        var result = await QueryAsync("query Sources { sources { nodes { id name lang } } }", "sources", null, ct);
        return result.Field("nodes").Rows(1000).Select(item => new ReadingSource(
            item.Identifier(), item.Text("name", 120) ?? throw ProviderHttp.Incompatible(),
            item.Text("lang", 32) switch { "localsourcelang" => null, var lang => lang }))
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ThenBy(item => item.Language).ToArray();
    }

    public async Task<EditionMatches> SearchAsync(ReadingSource source, string query, int page, CancellationToken ct)
    {
        var result = await QueryAsync("""
            mutation Search($input: FetchSourceMangaInput!) {
              fetchSourceManga(input: $input) { hasNextPage mangas { id sourceId title author } }
            }
            """, "fetchSourceManga", new { source = source.Id, type = "SEARCH", query, page }, ct);
        var matches = result.Field("mangas").Rows(500)
            .Where(item => item.Identifier("sourceId") == source.Id)
            .Select(item => new EditionMatch(item.Identifier(), item.Text("title") ?? throw ProviderHttp.Incompatible(),
                item.Text("author"), source.Language)).DistinctBy(match => match.Id).ToArray();
        return new(matches, result.Field("hasNextPage").ValueKind == JsonValueKind.True);
    }

    public async Task<IReadOnlyList<ReadingChapter>> ChaptersAsync(ReadingEdition edition, CancellationToken ct)
    {
        var result = await QueryAsync("""
            mutation Chapters($input: FetchMangaAndChaptersInput!) {
              fetchMangaAndChapters(input: $input) {
                manga { id sourceId }
                chapters { id name sourceOrder chapterNumber pageCount scanlator uploadDate }
              }
            }
            """, "fetchMangaAndChapters", new { id = Id(edition.ExternalId), fetchChapters = true, fetchManga = true }, ct);
        var manga = result.Field("manga");
        if (manga.Identifier() != edition.ExternalId || manga.Identifier("sourceId") != edition.Source.Id)
            throw new ReadingException("The selected edition has moved. Search this source again.");
        return result.Field("chapters").Rows(ProviderData.MaxChapters).OrderBy(row => row.Number("sourceOrder"))
            .Select(row =>
            {
                var number = row.Text("chapterNumber", 30);
                var count = row.Number("pageCount");
                var label = row.Text("name", 160) ?? (number == null ? "Extra" : $"Chapter {number}");
                var date = long.TryParse(row.Text("uploadDate"), out var millis) && millis is > 0 and < 253402300800000
                    ? DateTimeOffset.FromUnixTimeMilliseconds(millis).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
                return new ReadingChapter(row.Identifier(), label, row.Text("scanlator", 100), date, count > 0 ? count : null, number);
            }).DistinctBy(chapter => chapter.Id).ToArray();
    }

    public async Task<IReadOnlyList<string>> PagePathsAsync(ReadingEdition edition, ReadingChapter chapter, CancellationToken ct)
    {
        var result = await QueryAsync("""
            mutation Pages($input: FetchChapterPagesInput!) {
              fetchChapterPages(input: $input) { chapter { id mangaId } pages }
            }
            """, "fetchChapterPages", new { chapterId = Id(chapter.Id) }, ct);
        var owner = result.Field("chapter");
        if (owner.Identifier() != chapter.Id || owner.Identifier("mangaId") != edition.ExternalId)
            throw ProviderHttp.Incompatible();
        return result.Field("pages").Rows(ProviderData.MaxPages).Select((element, index) =>
        {
            var path = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
            var match = path is { Length: < 160 } ? PageRoute().Match(path) : Match.Empty;
            if (!match.Success || match.Groups[1].Value != edition.ExternalId
                || match.Groups[2].Value != index.ToString(CultureInfo.InvariantCulture))
                throw new ReadingException("Suwayomi returned an unsupported page path. Check your server version.");
            return path![1..];
        }).ToArray();
    }

    private static int Id(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : throw ProviderHttp.Incompatible();

    [GeneratedRegex(@"\A/api/v1/manga/([0-9]+)/chapter/[0-9]+/page/([0-9]+)\z")]
    private static partial Regex PageRoute();
}
