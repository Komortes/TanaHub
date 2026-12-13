namespace TanaHub.Domain.Models;

public sealed record MediaTitle(
    string Romaji,
    string? English = null,
    string? Native = null)
{
    public string DisplayTitle => English ?? Romaji;

    public IReadOnlyList<string> AlternativeTitles { get; init; } = [];

    public string? FindMatch(string search)
    {
        bool Contains(string? value) => value?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;
        if (Contains(English)) return English;
        if (Contains(Romaji)) return Romaji;
        if (Contains(Native)) return Native;
        return AlternativeTitles.FirstOrDefault(Contains);
    }
}
