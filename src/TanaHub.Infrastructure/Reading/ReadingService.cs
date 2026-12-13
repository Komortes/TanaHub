using TanaHub.Application.Services;

namespace TanaHub.Infrastructure.Reading;

// The reader has its own sequential sidecar. Retain one chapter list and
// one active session (a page manifest or an open comic file).
internal sealed class ReadingService(ReadingStore store, HttpClient client, HttpClient mangaDexClient) : IReadingService, IDisposable
{
    private abstract record Session(string ChapterId, string Label, int PageCount)
    {
        public string Ticket { get; } = Guid.NewGuid().ToString("N");
        public HashSet<int> Loaded { get; } = [];
        public ChapterSession Summary => new(Ticket, PageCount);
    }

    private sealed record Remote(ReadingEdition Edition, ReadingChapter Chapter, IReadOnlyList<string> Paths)
        : Session(Chapter.Id, Chapter.Label, Paths.Count);

    private sealed record Local(ComicArchive Book) : Session("cbz", "Local comic", Book.Count);

    private ChapterList? current;
    private Session? session;

    public ReadingState State(string? mediaId) => store.State(mediaId);

    private IChapterProvider Adapter(string kind, ProviderHttp http) => kind switch
    {
        "Suwayomi" => new SuwayomiProvider(http),
        "Komga" => new KomgaProvider(http),
        "MangaDex" => new MangaDexProvider(new ProviderHttp(mangaDexClient, new Uri(MangaDexProvider.Address))),
        _ => throw new ReadingException("Choose a supported reading server.")
    };

    private (ReadingServer Server, ProviderHttp Http) Connect(string serverId)
    {
        var (server, secret) = store.Connection(serverId);
        return (server, ProviderHttp.ForServer(client, server, secret));
    }

    private static ReadingSource Source(ReadingServer server, string id) =>
        server.Kind == "MangaDex" && id != "catalog" ? MangaDexProvider.Translation(id) :
        server.Sources.FirstOrDefault(source => source.Id == id)
        ?? throw new ReadingException("This source is unavailable. Refresh the server in Settings.");

    public Task<ReadingServer> ConnectAsync(string kind, string name, string address, string? username,
        string? password, string? apiKey, bool allowInsecureLan, CancellationToken ct)
    {
        var root = ProviderHttp.ValidateAddress(address, allowInsecureLan);
        var (authentication, secret) = ProviderHttp.Credentials(kind, username, password, apiKey);
        if (kind == "MangaDex")
        {
            if (address != MangaDexProvider.Address || authentication != "None")
                throw new ReadingException("Use the public MangaDex connection without credentials.");
            name = "MangaDex";
        }
        if (name.Any(char.IsControl)) throw new ReadingException("Choose a single-line server name.");
        var label = string.IsNullOrWhiteSpace(name) ? $"{kind} · {root.Authority}" : name.Trim();
        var server = new ReadingServer(Guid.NewGuid().ToString("N"), kind, label, root.AbsoluteUri.TrimEnd('/'), authentication, []);
        return CheckAndSaveAsync(server, secret, ct);
    }

    public Task<ReadingServer> RefreshAsync(string serverId, CancellationToken ct)
    {
        var (server, secret) = store.Connection(serverId);
        return CheckAndSaveAsync(server, secret, ct);
    }

    private async Task<ReadingServer> CheckAndSaveAsync(ReadingServer server, string secret, CancellationToken ct)
    {
        var provider = Adapter(server.Kind, ProviderHttp.ForServer(client, server, secret));
        var sources = await provider.SourcesAsync(ct);
        var saved = store.SaveServer(server with { Sources = sources.DistinctBy(source => source.Id).ToArray() }, secret);
        Invalidate(saved.Id);
        return saved;
    }

    public void Disconnect(string serverId)
    {
        store.Disconnect(serverId);
        Invalidate(serverId);
    }

    private void Invalidate(string serverId)
    {
        if (current?.Edition.ServerId == serverId) current = null;
        if (session is Remote remote && remote.Edition.ServerId == serverId) session = null;
    }

    public Task<EditionMatches> SearchAsync(string serverId, string sourceId, string query, int page, CancellationToken ct)
    {
        var (server, http) = Connect(serverId);
        return Adapter(server.Kind, http).SearchAsync(Source(server, sourceId), query, page, ct);
    }

    public async Task<ChapterList> LinkAsync(string mediaId, string serverId, string sourceId,
        string externalId, string title, CancellationToken ct)
    {
        if (!ProviderData.SafeId(externalId)) throw new ReadingException("Choose an edition from the search results.");
        var (server, http) = Connect(serverId);
        var edition = new ReadingEdition(Guid.NewGuid().ToString("N"), mediaId, serverId,
            Source(server, sourceId), externalId, title, null);
        var chapters = await Adapter(server.Kind, http).ChaptersAsync(edition, ct);
        // Only persist the user-confirmed mapping after the provider accepted it.
        return current = new ChapterList(store.SaveEdition(edition), chapters);
    }

    public void Unlink(string editionId)
    {
        store.Unlink(editionId);
        if (session is Remote remote && remote.Edition.Id == editionId) session = null;
        if (current?.Edition.Id == editionId) current = null;
    }

    public async Task<ChapterList> ChaptersAsync(string editionId, CancellationToken ct)
    {
        var edition = store.Edition(editionId);
        var (server, http) = Connect(edition.ServerId);
        Source(server, edition.Source.Id);
        var chapters = await Adapter(server.Kind, http).ChaptersAsync(edition, ct);
        return current = new ChapterList(edition, chapters);
    }

    public async Task<ChapterSession> OpenAsync(string editionId, string chapterId, CancellationToken ct)
    {
        var list = current?.Edition.Id == editionId ? current : await ChaptersAsync(editionId, ct);
        var chapter = list.Items.FirstOrDefault(item => item.Id == chapterId)
            ?? throw new ReadingException("This chapter is no longer available. Choose another chapter or edition.");
        var (server, http) = Connect(list.Edition.ServerId);
        var paths = await Adapter(server.Kind, http).PagePathsAsync(list.Edition, chapter, ct);
        if (paths.Count == 0) throw new ReadingException("No readable pages in this chapter. Check the source or try another chapter.");
        var remote = new Remote(list.Edition, chapter, paths);
        Replace(remote);
        return remote.Summary;
    }

    public async Task<LocalBook> OpenComicAsync(string path, CancellationToken ct)
    {
        var book = await ComicArchive.OpenAsync(path, ct);
        try
        {
            var mark = store.LocalBookmark(book.Fingerprint);
            var local = new Local(book);
            var title = Path.GetFileNameWithoutExtension(path);
            Replace(local);
            return new LocalBook(string.IsNullOrWhiteSpace(title) ? "Local comic" : title, local.Summary, mark);
        }
        catch { book.Dispose(); throw; }
    }

    private Session Active(string ticket, int page)
    {
        if (session == null || session.Ticket != ticket)
            throw new ReadingException("This reading session has ended. Reopen the chapter.");
        if (page < 1 || page > session.PageCount) throw new ReadingException("This page is outside the chapter.");
        return session;
    }

    public async Task<byte[]> PageAsync(string ticket, int page, CancellationToken ct)
    {
        var active = Active(ticket, page);
        var bytes = active switch
        {
            Local local => await local.Book.PageAsync(page, ct),
            Remote remote => await Connect(remote.Edition.ServerId).Http.ImageAsync(remote.Paths[page - 1], ct),
            _ => throw new ReadingException("Reopen the chapter.")
        };
        active.Loaded.Add(page);
        return bytes;
    }

    public ReadingBookmark Bookmark(string ticket, int page, int offset = 0, ReaderView? view = null)
    {
        var active = Active(ticket, page);
        if (!active.Loaded.Contains(page)) throw new ReadingException("Wait for the page to load before saving your place.");
        if (offset is < 0 or > 10000) throw new ReadingException("Invalid position within the page.");
        if (view != null && (view.Layout is not ("scroll" or "single" or "spread")
            || view.Zoom is < 50 or > 200 || view.Zoom % 25 != 0))
            throw new ReadingException("Invalid reader layout or zoom.");
        var mark = new ReadingBookmark(active.ChapterId, active.Label, page, active.PageCount,
            DateTimeOffset.UtcNow, offset, view);
        if (active is Local local) store.SaveLocalBookmark(local.Book.Fingerprint, mark);
        else if (active is Remote remote) store.SaveBookmark(remote.Edition.Id, mark);
        return mark;
    }

    private void Replace(Session? next)
    {
        if (session is Local local) local.Book.Dispose();
        session = next;
    }

    public void Close(string ticket)
    {
        if (session?.Ticket == ticket) Replace(null);
    }

    public void Dispose() => Replace(null);
}
