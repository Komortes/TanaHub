using System.Text.Json;
using TanaHub.Application.Services;

namespace TanaHub.Infrastructure.Reading;

internal interface IChapterProvider
{
    Task<IReadOnlyList<ReadingSource>> SourcesAsync(CancellationToken ct);
    Task<EditionMatches> SearchAsync(ReadingSource source, string query, int page, CancellationToken ct);
    Task<IReadOnlyList<ReadingChapter>> ChaptersAsync(ReadingEdition edition, CancellationToken ct);
    Task<IReadOnlyList<string>> PagePathsAsync(ReadingEdition edition, ReadingChapter chapter, CancellationToken ct);
}

internal static class ProviderData
{
    internal const int MaxChapters = 5000;
    internal const int MaxPages = 2500;

    internal static JsonElement Field(this JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var item) ? item : default;

    internal static string? Text(this JsonElement parent, string name, int maximum = 220)
    {
        var item = parent.Field(name);
        var value = item.ValueKind switch
        {
            JsonValueKind.String => item.GetString(),
            JsonValueKind.Number => item.GetRawText(),
            _ => null
        };
        if (string.IsNullOrWhiteSpace(value)) return null;
        value = value.Trim();
        if (value.Length > maximum) value = value[..(char.IsHighSurrogate(value[maximum - 1]) ? maximum - 1 : maximum)];
        return value.Any(char.IsControl) ? string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : value;
    }

    internal static string Identifier(this JsonElement parent, string name = "id")
    {
        var value = parent.Text(name, 129);
        if (value == null || value.Length > 128 || !SafeId(value)) throw ProviderHttp.Incompatible();
        return value;
    }

    internal static bool SafeId(string value) =>
        value.Length is > 0 and <= 128 && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    internal static int? Number(this JsonElement parent, string name) =>
        parent.Field(name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out var n) ? n : null;

    internal static JsonElement.ArrayEnumerator Rows(this JsonElement array, int max)
    {
        if (array.ValueKind != JsonValueKind.Array) throw ProviderHttp.Incompatible();
        if (array.GetArrayLength() > max)
            throw new ReadingException($"This result exceeds the limit of {max} items. Choose a smaller edition or source.");
        return array.EnumerateArray();
    }
}
