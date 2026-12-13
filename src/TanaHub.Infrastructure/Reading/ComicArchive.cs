using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using TanaHub.Application.Services;

namespace TanaHub.Infrastructure.Reading;

// One read-only CBZ selected by the native picker. Keep the handle open for the
// session so a path replacement cannot switch the book behind the bookmark.
internal sealed class ComicArchive : IDisposable
{
    private const int MaxBytes = 512 * 1024 * 1024;
    private const int MaxDirectoryBytes = 2 * 1024 * 1024;
    private const int MaxEntries = 5000;
    private const string InvalidArchive = "Cannot read this comic. Choose an unencrypted CBZ file with JPEG, PNG or WebP pages.";
    private static readonly StringComparer PageOrder = StringComparer.Create(
        CultureInfo.InvariantCulture, CompareOptions.NumericOrdering | CompareOptions.IgnoreCase);

    private readonly ZipArchive archive;
    private readonly ZipArchiveEntry[] pages;
    public string Fingerprint { get; }
    public int Count => pages.Length;

    private ComicArchive(ZipArchive archive, string fingerprint, ZipArchiveEntry[] pages)
    {
        this.archive = archive;
        this.pages = pages;
        Fingerprint = fingerprint;
    }

    public static async Task<ComicArchive> OpenAsync(string path, CancellationToken ct)
    {
        if (!Path.IsPathFullyQualified(path) || !Path.GetExtension(path).Equals(".cbz", StringComparison.OrdinalIgnoreCase))
            throw new ReadingException("Choose a local .cbz file.");
        FileStream? stream = null;
        ZipArchive? archive = null;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
            if (!stream.CanSeek || stream.Length is < 22 or > MaxBytes)
                throw new ReadingException("Choose a readable CBZ file up to 512 MiB.");
            CheckDirectorySize(stream);
            stream.Position = 0;
            archive = new ZipArchive(stream, ZipArchiveMode.Read);
            if (archive.Entries.Count > MaxEntries) throw new ReadingException(InvalidArchive);
            var pages = archive.Entries.Where(IsPage).OrderBy(entry => entry.FullName, PageOrder).ToArray();
            if (pages.Length == 0) throw new ReadingException(InvalidArchive);
            if (pages.Length > ProviderData.MaxPages) throw new ReadingException("Choose a comic with up to 2,500 pages.");
            if (pages.Any(page => page.IsEncrypted))
                throw new ReadingException("This comic is password protected. Choose an unencrypted CBZ file.");

            // Only scan the full file once the index has passed validation.
            stream.Position = 0;
            var fingerprint = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct));
            return new ComicArchive(archive, fingerprint, pages);
        }
        catch (Exception ex)
        {
            if (archive != null) archive.Dispose();
            else if (stream != null) await stream.DisposeAsync();
            if (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                throw new ReadingException(InvalidArchive);
            throw;
        }
    }

    private static bool IsPage(ZipArchiveEntry entry)
    {
        var path = entry.FullName.Replace('\\', '/');
        if (path.Split('/').Any(part => part.StartsWith('.') || part == "__MACOSX")) return false;
        return Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp";
    }

    // ZipArchive materializes the entire central directory on first access to
    // Entries. Limit it before that allocation. Only ordinary single-volume ZIP
    // files fit the reader's limits. Reject ZIP64 and split archives.
    private static void CheckDirectorySize(FileStream file)
    {
        const int recordSize = 22;
        var tail = new byte[Math.Min(file.Length, recordSize + ushort.MaxValue + 20)];
        file.Position = file.Length - tail.Length;
        file.ReadExactly(tail);
        var index = tail.AsSpan().LastIndexOf("PK\x05\x06"u8);
        if (index < 0 || index > tail.Length - recordSize) throw new ReadingException(InvalidArchive);
        var record = tail.AsSpan(index);
        var size = BinaryPrimitives.ReadUInt32LittleEndian(record[12..]);
        var offset = BinaryPrimitives.ReadUInt32LittleEndian(record[16..]);
        if (BinaryPrimitives.ReadUInt32LittleEndian(record[4..]) != 0
            || BinaryPrimitives.ReadUInt16LittleEndian(record[8..]) != BinaryPrimitives.ReadUInt16LittleEndian(record[10..])
            || BinaryPrimitives.ReadUInt16LittleEndian(record[10..]) > MaxEntries
            || BinaryPrimitives.ReadUInt16LittleEndian(record[20..]) != record.Length - recordSize
            || size > MaxDirectoryBytes || (long)offset + size != file.Length - record.Length
            || (index >= 20 && tail.AsSpan(index - 20).StartsWith("PK\x06\x07"u8)))
            throw new ReadingException("Choose a standard CBZ file with a smaller index and no split volumes.");
    }

    public async Task<byte[]> PageAsync(int page, CancellationToken ct)
    {
        var entry = pages[page - 1];
        if (entry.Length is <= 0 or > ProviderHttp.MaxImageBytes || entry.CompressedLength > ProviderHttp.MaxImageBytes + 65536)
            throw new ReadingException("This page is empty or larger than 16 MiB.");
        try
        {
            var bytes = new byte[(int)entry.Length];
            await using var input = entry.Open();
            await input.ReadExactlyAsync(bytes, ct);
            if (await input.ReadAsync(new byte[1], ct) != 0) throw new InvalidDataException();
            PageImage.Validate(bytes);
            return bytes;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or NotSupportedException)
        {
            throw new ReadingException("This page is damaged or uses an unsupported compression method.");
        }
    }

    public void Dispose() => archive.Dispose();
}
