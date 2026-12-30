using ChRM.Domain.Bible;

namespace ChRM.Infrastructure.Bible;

/// <summary>
/// Odkud vzít text k verši číslovanému podle ČSP. Skoro všude je to stejné číslo v Bible21; výjimky jsou zjištěné
/// porovnáním obou textů verš po verši (jinak rozdělené verše a patnáct veršů, které Bible21 vynechává).
/// </summary>
internal static class CspText
{
    /// <summary>Verše, které Bible21 nemá v textu – doplní je Kralická.</summary>
    private static readonly HashSet<string> OnlyInKralice =
    [
        "MAT.17:21", "MAT.18:11", "MAT.23:14", "MRK.7:16", "MRK.9:44", "MRK.9:46", "MRK.15:28", "LUK.17:36", "LUK.23:17",
        "JHN.5:4", "ACT.8:37", "ACT.15:34", "ACT.24:7", "ACT.28:29", "ROM.16:24",
    ];

    public static (string Translation, IReadOnlyList<(ChapterRef Chapter, int Verse)> Sources) SourceOf(ChapterRef chapter, int verse)
    {
        if (OnlyInKralice.Contains($"{chapter}:{verse}"))
        {
            return (BibleVersions.Kralice.Id, [(chapter, verse)]);
        }

        IReadOnlyList<(ChapterRef, int)> sources = (chapter.Book, chapter.Chapter, verse) switch
        {
            ("NUM", 25, 19) => [(new ChapterRef("NUM", 26), 1)],
            ("2CH", 28, 27) => [(chapter, 27), (chapter, 28)],
            ("NEH", 7, 67) => [(chapter, 67), (chapter, 68)],
            ("NEH", 7, > 67) => [(chapter, verse + 1)],
            ("JOB", 31, 40) => [(chapter, 40), (chapter, 41)],
            ("JHN", 7, 53) => [(new ChapterRef("JHN", 8), 1)],
            _ => [(chapter, verse)],
        };
        return (BibleVersions.Bible21.Id, sources);
    }
}
