using System.Text.Json;
using TanaHub.Application.Services;

namespace TanaHub.Bridge;

public sealed partial class BridgeHandler
{
    private async Task<object> ReadingAsync(string method, JsonElement args, bool binarySupported, CancellationToken ct)
    {
        var reader = Service<IReadingService>();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(35));
        var token = limit.Token;
        string Field(string name, int maximum = 128) => RequiredString(args, name, maximum);
        int Page() => Pagination(args, "page", 1, 2500);
        try
        {
            switch (method)
            {
                case "reading.state":
                    return reader.State(OptionalString(args, "mediaId", 200));
                case "reading.connect":
                    return await reader.ConnectAsync(Field("kind", 32), OptionalString(args, "name", 80) ?? "",
                        Field("address", 1024), OptionalString(args, "username", 256), OptionalString(args, "password", 1024),
                        OptionalString(args, "apiKey", 1024), Boolean(args, "allowInsecureLan", false), token);
                case "reading.refresh":
                    return await reader.RefreshAsync(Field("serverId"), token);
                case "reading.disconnect":
                    reader.Disconnect(Field("serverId"));
                    return new { disconnected = true };
                case "reading.search":
                    return await reader.SearchAsync(Field("serverId"), Field("sourceId"), Field("query", 300), Page(), token);
                case "reading.link":
                    return await reader.LinkAsync(MediaId(args), Field("serverId"), Field("sourceId"),
                        Field("externalId"), Field("title", 220), token);
                case "reading.unlink":
                    reader.Unlink(Field("editionId"));
                    return new { unlinked = true };
                case "reading.chapters":
                    return await reader.ChaptersAsync(Field("editionId"), token);
                case "reading.open":
                    return await reader.OpenAsync(Field("editionId"), Field("chapterId"), token);
                case "reading.local" when binarySupported:
                    // This command is reserved for the native file picker.
                    return await reader.OpenComicAsync(Field("path", 32768), token);
                case "reading.page" when binarySupported:
                    return await reader.PageAsync(Field("ticket"), Page(), token);
                case "reading.bookmark":
                    return reader.Bookmark(Field("ticket"), Page(),
                        args.TryGetProperty("offset", out _) ? RequiredInteger(args, "offset", 0, 10000) : 0,
                        ReadView(args));
                case "reading.close":
                    reader.Close(Field("ticket"));
                    return new { closed = true };
                default:
                    throw new BridgeException("method_not_found", "Unknown reading method.");
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ReadingException("The reading server took too long to respond. Try again.");
        }
    }

    private static ReaderView? ReadView(JsonElement args)
    {
        if (!args.TryGetProperty("view", out var view) || view.ValueKind == JsonValueKind.Null) return null;
        if (view.ValueKind != JsonValueKind.Object) throw Validation("Invalid reading preferences.");
        return new ReaderView(RequiredString(view, "layout", 10), RequiredInteger(view, "zoom", 50, 200),
            Boolean(view, "rightToLeft", false), Boolean(view, "coverAlone", true), Boolean(view, "gapless", false));
    }
}
