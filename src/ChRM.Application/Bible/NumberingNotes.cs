using System.Globalization;
using ChRM.Domain.Bible;

namespace ChRM.Application.Bible;

/// <summary>Upozornění u kapitoly, kterou mají jiné Bible očíslovanou jinak – ať člověk ví, co přesně vybírá.</summary>
internal static class NumberingNotes
{
    public static IReadOnlyList<string> For(BibleVersion version, ChapterRef chapter)
    {
        var here = version.LastVerse(chapter);
        var others = BibleVersions.All
            .Where(v => v.LastVerse(chapter) != here)
            .GroupBy(v => v.LastVerse(chapter))
            .Select(g => $"{string.Join(", ", g.Select(v => v.Name))} {(g.Key is { } last ? last.ToString(CultureInfo.InvariantCulture) : L.T("ji nemá", "does not have it"))}")
            .ToList();
        List<string> notes = [];
        if (others.Count > 0)
        {
            notes.Add(L.T(
                $"Tahle kapitola je v různých Biblích očíslovaná jinak. Počet veršů: {version.Name} {here}, {string.Join(", ", others)}. Tady platí čísla podle {version.Name}.",
                $"This chapter is numbered differently in other Bibles. Verses: {version.Name} {here}, {string.Join(", ", others)}. The numbers here follow {version.Name}."));
        }

        return notes;
    }
}
