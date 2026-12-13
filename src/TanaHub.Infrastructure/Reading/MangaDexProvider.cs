using System.Text.Json;
using TanaHub.Application.Services;

namespace TanaHub.Infrastructure.Reading;

// Public metadata only. Opening a chapter stays on MangaDex so its reader
// handles availability, distribution and any external publisher hand-off.
internal sealed class MangaDexProvider(ProviderHttp http) : IChapterProvider
{
    internal const string Address = "https://api.mangadex.org";
    private const string Ratings = "contentRating[]=safe&contentRating[]=suggestive";

    public Task<IReadOnlyList<ReadingSource>> SourcesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ReadingSource>>([new("catalog", "MangaDex", null)]);

    internal static ReadingSource Translation(string id)
    {
        if (id.Length is < 2 or > 12 || id == "catalog" || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            throw new ReadingException("Choose a MangaDex translation language.");
        return new ReadingSource(id, "MangaDex", id);
    }

    private static Guid? TitleId(string value)
    {
        if (Guid.TryParseExact(value, "D", out var id)) return id;
        if (!value.Contains("://", StringComparison.Ordinal)) return null;
        if (Uri.TryCreate(value, UriKind.Absolute, out var link) && link.Scheme == "https"
            && link.Host == "mangadex.org" && link.UserInfo == "" && link.IsDefaultPort
            && link.AbsolutePath.Split('/') is ["", "title", var part, ..] && Guid.TryParseExact(part, "D", out id))
            return id;
        throw new ReadingException("Use a MangaDex title link or search by name.");
    }

    public async Task<EditionMatches> SearchAsync(ReadingSource source, string query, int page, CancellationToken ct)
    {
        const int size = 20;
        var id = TitleId(query);
        var path = id != null ? $"manga/{id:D}?includes[]=author"
            : $"manga?limit={size}&offset={(page - 1) * size}&title={Uri.EscapeDataString(query)}&includes[]=author&{Ratings}";
        var result = await http.JsonAsync(path, null, ct);
        var data = result.Field("data");
        var rows = id != null ? [data] : data.Rows(size).ToArray();
        var matches = new List<EditionMatch>();
        foreach (var item in rows)
        {
            var attrs = item.Field("attributes");
            if (attrs.Text("contentRating") is not ("safe" or "suggestive")) continue;
            var titles = attrs.Field("title");
            if (titles.ValueKind != JsonValueKind.Object) continue;
            var title = titles.Text("en") ?? titles.Text("ja-ro")
                ?? titles.EnumerateObject().Select(pair => titles.Text(pair.Name)).FirstOrDefault(name => name != null);
            if (title == null || !Guid.TryParseExact(item.Identifier(), "D", out var mangaId)) continue;
            var languages = attrs.Field("availableTranslatedLanguages");
            var choices = languages.ValueKind == JsonValueKind.Array
                ? languages.Rows(256).Where(l => l.ValueKind == JsonValueKind.String)
                    .Select(l => l.GetString()!).Where(lang => lang.Length is >= 2 and <= 12 && ProviderData.SafeId(lang))
                    .Distinct().Order().ToArray() : [];
            matches.Add(new EditionMatch(mangaId.ToString("D"), title, Credits(item, "author"), null, choices));
        }
        return new(matches, id == null && page * size < result.Number("total"));
    }

    public async Task<IReadOnlyList<ReadingChapter>> ChaptersAsync(ReadingEdition edition, CancellationToken ct)
    {
        if (!Guid.TryParseExact(edition.ExternalId, "D", out var mangaId)) throw ProviderHttp.Incompatible();
        var language = Translation(edition.Source.Id).Id;
        var chapters = new List<ReadingChapter>();
        const int size = 500;
        for (var offset = 0; offset < ProviderData.MaxChapters;)
        {
            var path = $"manga/{mangaId:D}/feed?limit={size}&offset={offset}&order[volume]=asc&order[chapter]=asc"
                + $"&includes[]=scanlation_group&translatedLanguage[]={language}&{Ratings}";
            var result = await http.JsonAsync(path, null, ct);
            var rows = result.Field("data").Rows(size).ToArray();
            foreach (var item in rows)
            {
                var attrs = item.Field("attributes");
                if (attrs.Field("isUnavailable").ValueKind == JsonValueKind.True
                    || attrs.Text("translatedLanguage") != language
                    || !Guid.TryParseExact(item.Identifier(), "D", out var chapterId)) continue;
                var number = attrs.Text("chapter", 28);
                var title = attrs.Text("title", 120);
                var label = number == null ? title ?? "Extra" : $"Chapter {number}" + (title == null ? "" : $" · {title}");
                var date = attrs.Text("publishAt");
                var pages = attrs.Number("pages");
                chapters.Add(new ReadingChapter(chapterId.ToString("D"), label, Credits(item, "scanlation_group"),
                    date is { Length: >= 10 } ? date[..10] : null, pages > 0 ? pages : null, number));
            }
            offset += rows.Length;
            if (rows.Length == 0 || offset >= (result.Number("total") ?? 0))
                return chapters.DistinctBy(chapter => chapter.Id).ToArray();
            await Task.Delay(350, ct);
        }
        throw new ReadingException("This translation has too many chapters to list. Open the title on MangaDex.");
    }

    private static string? Credits(JsonElement item, string type)
    {
        var links = item.Field("relationships");
        if (links.ValueKind != JsonValueKind.Array) return null;
        var credits = links.Rows(500).Where(link => link.Text("type") == type)
            .Select(link => link.Field("attributes").Text("name", 100)).Where(name => name != null).Distinct();
        var names = string.Join(", ", credits);
        return names.Length == 0 ? null : names;
    }

    public Task<IReadOnlyList<string>> PagePathsAsync(ReadingEdition edition, ReadingChapter chapter, CancellationToken ct) =>
        throw new ReadingException("Open this chapter on MangaDex.");
}
