using System.Globalization;
using System.Text.Json;
using TanaHub.Application.Services;

namespace TanaHub.Infrastructure.Reading;

internal sealed class AniListWatchLinks(HttpClient client) : IWatchLinkService
{
    private readonly ProviderHttp http = new(client, new Uri("https://graphql.anilist.co/"));

    public async Task<WatchOptions> LinksAsync(string mediaId, CancellationToken ct)
    {
        if (!mediaId.StartsWith("anilist:", StringComparison.OrdinalIgnoreCase)
            || !int.TryParse(mediaId.AsSpan(8), NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id < 1)
            throw new ReadingException("Episode links require an AniList anime ID.");
        var response = await http.JsonAsync("", new
        {
            query = """
                query Watch($id: Int!) {
                  Media(id: $id, type: ANIME) {
                    id
                    streamingEpisodes { site title url }
                    externalLinks { type site url }
                  }
                }
                """,
            variables = new { id }
        }, ct);
        var media = response.Field("data").Field("Media");
        if (media.Number("id") != id)
            throw new ReadingException("AniList could not find this anime. Try again later.");
        return new(Links(media.Field("streamingEpisodes"), true), Links(media.Field("externalLinks"), false));
    }

    private static WatchLink[] Links(JsonElement items, bool episodes)
    {
        if (items.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return [];
        var result = new List<WatchLink>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items.Rows(3000))
        {
            if (!episodes && item.Text("type") != "STREAMING") continue;
            var raw = item.Text("url", 1025);
            if (raw is not { Length: <= 1024 } || !Uri.TryCreate(raw, UriKind.Absolute, out var uri)
                || uri.Scheme is not ("http" or "https") || !uri.IsDefaultPort
                || uri.UserInfo != "" || uri.HostNameType != UriHostNameType.Dns || uri.IsLoopback
                || !uri.Host.Contains('.') || uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)) continue;
            // Many AniList records still use legacy HTTP links for Crunchyroll.
            var url = new UriBuilder(uri) { Scheme = "https", Port = -1 }.Uri.AbsoluteUri;
            if (url.Length > 1024 || !seen.Add(url)) continue;
            var site = item.Text("site", 80) ?? uri.IdnHost;
            result.Add(new WatchLink(site, episodes ? item.Text("title", 180) ?? "Watch episode" : site, url));
        }
        return result.ToArray();
    }
}
