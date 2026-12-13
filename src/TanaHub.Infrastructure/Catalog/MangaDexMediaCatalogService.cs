using System.Net.Http.Json;
using System.Text.Json.Serialization;
using TanaHub.Application.Common;
using TanaHub.Application.Queries;
using TanaHub.Application.Services;
using TanaHub.Domain.Enums;
using TanaHub.Domain.Models;

namespace TanaHub.Infrastructure.Catalog;

internal sealed class MangaDexMediaCatalogService : IMediaCatalogService
{
    private const string BaseUrl = "https://api.mangadex.org";
    private const string CoverBase = "https://uploads.mangadex.org/covers";

    private readonly HttpClient httpClient;
    private readonly OfflineCatalogCache offlineCache;

    public bool OfflineCacheEnabled { get; set; } = true;

    public MangaDexMediaCatalogService(HttpClient httpClient, OfflineCatalogCache offlineCache)
    {
        this.httpClient = httpClient;
        this.offlineCache = offlineCache;
    }

    public async Task<Result<PagedResult<MediaItem>>> SearchAsync(
        MediaSearchQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.Page < 1)
            return Failure<PagedResult<MediaItem>>("Page must be greater than zero.");
        if (query.PageSize < 1)
            return Failure<PagedResult<MediaItem>>("Page size must be greater than zero.");

        var limit = Math.Min(query.PageSize, 100);
        var offset = (query.Page - 1) * limit;

        var url = $"{BaseUrl}/manga?limit={limit}&offset={offset}&includes[]=cover_art&contentRating[]=safe&contentRating[]=suggestive";

        if (!string.IsNullOrWhiteSpace(query.SearchText))
            url += $"&title={Uri.EscapeDataString(query.SearchText)}";

        var status = ToMangaDexStatus(query.ReleaseStatus);
        if (status is not null)
            url += $"&status[]={status}";

        url += ToMangaDexOrder(query.Sort);

        try
        {
            var response = await httpClient.GetFromJsonAsync<MangaDexListResponse>(url, cancellationToken);
            if (response is null)
                return Failure<PagedResult<MediaItem>>("Empty response from MangaDex.");

            var items = response.Data.Select(ToMediaItem).ToArray();
            await RememberAsync(items, cancellationToken);
            return Result<PagedResult<MediaItem>>.Success(
                new PagedResult<MediaItem>(items, query.Page, limit, response.Total));
        }
        catch (HttpRequestException ex)
        {
            return Failure<PagedResult<MediaItem>>($"MangaDex unavailable: {ex.Message}");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failure<PagedResult<MediaItem>>("MangaDex request timed out.");
        }
    }

    public async Task<Result<MediaItem>> GetByIdAsync(
        string mediaId,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseId(mediaId, out var uuid))
            return Failure<MediaItem>($"Invalid MangaDex id: {mediaId}");

        var url = $"{BaseUrl}/manga/{uuid}?includes[]=cover_art";
        try
        {
            var response = await httpClient.GetFromJsonAsync<MangaDexSingleResponse>(url, cancellationToken);
            if (response?.Data is null)
                return Failure<MediaItem>("Not found on MangaDex.");

            var item = ToMediaItem(response.Data);
            await RememberAsync([item], cancellationToken);
            return Result<MediaItem>.Success(item);
        }
        catch (HttpRequestException ex)
        {
            return Failure<MediaItem>($"MangaDex unavailable: {ex.Message}");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failure<MediaItem>("MangaDex request timed out.");
        }
    }

    private async Task RememberAsync(IEnumerable<MediaItem> items, CancellationToken ct)
    {
        if (!OfflineCacheEnabled) return;
        // A title can be added directly from search. The library only reads local
        // metadata on the next launch, even if the preferred provider changes.
        offlineCache.PutRange(items);
        try
        {
            await offlineCache.FlushAsync(ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Return live results. The cache keeps pending changes for the next flush.
        }
    }

    private static MediaTitle ToTitle(MangaDexManga manga)
    {
        var attrs = manga.Attributes;
        var titles = attrs.Title ?? [];
        var translations = attrs.AltTitles ?? [];
        var english = titles.GetValueOrDefault("en");
        var native = attrs.OriginalLanguage is { Length: > 0 } language
            ? titles.GetValueOrDefault(language) ?? translations.Select(names => names.GetValueOrDefault(language))
                .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
            : titles.GetValueOrDefault("ja");
        var romaji = titles.GetValueOrDefault("ja-ro") ?? english ?? titles.Values.FirstOrDefault() ?? native ?? $"mangadex:{manga.Id}";

        // Translations are search aliases. They do not replace the displayed edition name.
        var aliases = titles.Values.Concat(translations.SelectMany(names => names.Values))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Except([romaji, english ?? string.Empty, native ?? string.Empty], StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new MediaTitle(romaji, english, native) { AlternativeTitles = aliases };
    }

    private static Manga ToMediaItem(MangaDexManga manga)
    {
        var attrs = manga.Attributes;

        var formatTag = attrs.Tags?
            .Where(t => t.Attributes?.Group == "format")
            .Select(t => t.Attributes?.Name?.GetValueOrDefault("en")?.ToLowerInvariant())
            .FirstOrDefault(v => v is not null);

        var format = formatTag switch
        {
            "oneshot" => MediaFormat.OneShot,
            "doujinshi" => MediaFormat.Special,
            _ => MediaFormat.Manga,
        };

        var status = attrs.Status switch
        {
            "ongoing" => MediaReleaseStatus.Releasing,
            "completed" => MediaReleaseStatus.Finished,
            "cancelled" => MediaReleaseStatus.Cancelled,
            "hiatus" => MediaReleaseStatus.Hiatus,
            _ => MediaReleaseStatus.Unknown,
        };

        Uri? poster = null;
        var cover = manga.Relationships?.FirstOrDefault(r => r.Type == "cover_art");
        if (cover?.Attributes?.FileName is string fileName)
            poster = new Uri($"{CoverBase}/{manga.Id}/{fileName}.256.jpg");

        var desc = attrs.Description?.GetValueOrDefault("en");
        var genres = attrs.Tags?
            .Where(t => t.Attributes?.Group == "genre")
            .Select(t => t.Attributes?.Name?.GetValueOrDefault("en") ?? string.Empty)
            .Where(g => g.Length > 0)
            .ToArray() ?? [];

        return new Manga($"mangadex:{manga.Id}", ToTitle(manga), format, status)
        {
            StartYear = attrs.Year,
            Description = desc,
            Genres = genres,
            Images = new MediaImages(poster),
        };
    }

    private static bool TryParseId(string mediaId, out string uuid)
    {
        uuid = string.Empty;
        if (!mediaId.StartsWith("mangadex:", StringComparison.OrdinalIgnoreCase)) return false;
        uuid = mediaId["mangadex:".Length..];
        return !string.IsNullOrWhiteSpace(uuid);
    }

    private static string? ToMangaDexStatus(MediaReleaseStatus? s) => s switch
    {
        MediaReleaseStatus.Releasing => "ongoing",
        MediaReleaseStatus.Finished => "completed",
        MediaReleaseStatus.Cancelled => "cancelled",
        MediaReleaseStatus.Hiatus => "hiatus",
        _ => null,
    };

    private static string ToMangaDexOrder(MediaSearchSort sort) => sort switch
    {
        MediaSearchSort.Newest => "&order[createdAt]=desc",
        MediaSearchSort.Score => "&order[rating]=desc",
        _ => "&order[followedCount]=desc",
    };

    private static Result<T> Failure<T>(string message)
        => Result<T>.Failure(ApplicationError.Validation(message));

    // ── JSON DTOs ──────────────────────────────────────────────────────────────

    private sealed class MangaDexListResponse
    {
        [JsonPropertyName("data")] public List<MangaDexManga> Data { get; init; } = [];
        [JsonPropertyName("total")] public int Total { get; init; }
    }

    private sealed class MangaDexSingleResponse
    {
        [JsonPropertyName("data")] public MangaDexManga? Data { get; init; }
    }

    private sealed class MangaDexManga
    {
        [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
        [JsonPropertyName("attributes")] public MangaDexMangaAttrs Attributes { get; init; } = new();
        [JsonPropertyName("relationships")] public List<MangaDexRelationship>? Relationships { get; init; }
    }

    private sealed class MangaDexMangaAttrs
    {
        [JsonPropertyName("title")] public Dictionary<string, string>? Title { get; init; }
        [JsonPropertyName("altTitles")] public List<Dictionary<string, string>>? AltTitles { get; init; }
        [JsonPropertyName("originalLanguage")] public string? OriginalLanguage { get; init; }
        [JsonPropertyName("description")] public Dictionary<string, string>? Description { get; init; }
        [JsonPropertyName("status")] public string? Status { get; init; }
        [JsonPropertyName("year")] public int? Year { get; init; }
        [JsonPropertyName("publicationDemographic")] public string? Demographic { get; init; }
        [JsonPropertyName("tags")] public List<MangaDexTag>? Tags { get; init; }
    }

    private sealed class MangaDexTag
    {
        [JsonPropertyName("attributes")] public MangaDexTagAttrs? Attributes { get; init; }
    }

    private sealed class MangaDexTagAttrs
    {
        [JsonPropertyName("name")] public Dictionary<string, string>? Name { get; init; }
        [JsonPropertyName("group")] public string? Group { get; init; }
    }

    private sealed class MangaDexRelationship
    {
        [JsonPropertyName("type")] public string? Type { get; init; }
        [JsonPropertyName("attributes")] public MangaDexRelAttrs? Attributes { get; init; }
    }

    private sealed class MangaDexRelAttrs
    {
        [JsonPropertyName("fileName")] public string? FileName { get; init; }
    }
}
