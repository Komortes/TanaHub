namespace TanaHub.Application.Services;

// External IDs are opaque and case-sensitive. A page bookmark is independent
// of the user's integer episode/chapter counter and their provider's read flags.
public sealed record ReadingSource(string Id, string Name, string? Language);
public sealed record ReadingServer(
    string Id, string Kind, string Name, string Address, string Authentication,
    IReadOnlyList<ReadingSource> Sources);
public sealed record ReaderView(string Layout, int Zoom, bool RightToLeft, bool CoverAlone, bool Gapless);
// Offset is measured in ten-thousandths of the page height, independent of screen size.
public sealed record ReadingBookmark(
    string ChapterId, string Label, int Page, int PageCount, DateTimeOffset SavedAt,
    int Offset = 0, ReaderView? View = null);
public sealed record ReadingEdition(
    string Id, string MediaId, string ServerId, ReadingSource Source, string ExternalId,
    string Title, ReadingBookmark? Bookmark);
public sealed record ReadingState(IReadOnlyList<ReadingServer> Servers, IReadOnlyList<ReadingEdition> Editions);
public sealed record EditionMatch(string Id, string Title, string? Author, string? Language,
    IReadOnlyList<string>? Translations = null);
public sealed record EditionMatches(IReadOnlyList<EditionMatch> Items, bool HasNextPage);
public sealed record ReadingChapter(
    string Id, string Label, string? Group, string? Date, int? PageCount, string? Number);
public sealed record ChapterList(ReadingEdition Edition, IReadOnlyList<ReadingChapter> Items);
public sealed record ChapterSession(string Ticket, int PageCount);
public sealed record LocalBook(string Title, ChapterSession Session, ReadingBookmark? Bookmark);
public sealed record WatchLink(string Site, string Title, string Url);
public sealed record WatchOptions(IReadOnlyList<WatchLink> Episodes, IReadOnlyList<WatchLink> Services);

// Only messages authored by our adapters may be displayed in the UI.
public sealed class ReadingException(string message) : Exception(message);

public interface IReadingService
{
    ReadingState State(string? mediaId);
    Task<ReadingServer> ConnectAsync(string kind, string name, string address, string? username,
        string? password, string? apiKey, bool allowInsecureLan, CancellationToken ct);
    Task<ReadingServer> RefreshAsync(string serverId, CancellationToken ct);
    void Disconnect(string serverId);
    Task<EditionMatches> SearchAsync(string serverId, string sourceId, string query, int page, CancellationToken ct);
    Task<ChapterList> LinkAsync(string mediaId, string serverId, string sourceId, string externalId, string title, CancellationToken ct);
    void Unlink(string editionId);
    Task<ChapterList> ChaptersAsync(string editionId, CancellationToken ct);
    Task<ChapterSession> OpenAsync(string editionId, string chapterId, CancellationToken ct);
    Task<LocalBook> OpenComicAsync(string path, CancellationToken ct);
    Task<byte[]> PageAsync(string ticket, int page, CancellationToken ct);
    ReadingBookmark Bookmark(string ticket, int page, int offset = 0, ReaderView? view = null);
    void Close(string ticket);
}

public interface IWatchLinkService
{
    Task<WatchOptions> LinksAsync(string mediaId, CancellationToken ct);
}
