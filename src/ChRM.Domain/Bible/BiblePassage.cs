using ChRM.Domain.Common;
using System.Globalization;

namespace ChRM.Domain.Bible;

/// <summary>Úsek k výkladu: celá kapitola („JHN.3“) nebo jen vybrané verše („JHN.3:16-18,20“).</summary>
public sealed record BiblePassage(ChapterRef Chapter, IReadOnlyList<int> Verses)
{
    public static BiblePassage? Parse(string? text)
    {
        var parts = text?.Split(':');
        if (parts is not { Length: 1 or 2 } || !ChapterRef.TryParse(parts[0], out var chapter))
        {
            return null;
        }

        if (parts.Length == 1)
        {
            return new BiblePassage(chapter, []);
        }

        var last = BibleVersions.All.Max(v => v.LastVerse(chapter) ?? 0);
        var verses = new SortedSet<int>();
        foreach (var range in parts[1].Split(','))
        {
            var ends = range.Split('-');
            if (ends.Length > 2 || !TryVerse(ends[0], out var from) || !TryVerse(ends[^1], out var to) || from < 1 || to < from || to > last)
            {
                return null;
            }

            verses.UnionWith(Enumerable.Range(from, to - from + 1));
        }

        return new BiblePassage(chapter, [.. verses]);
    }

    /// <summary>Je celý úsek v téhle Bibli? (Jóel 4 ani Žalm 51,21 v KJV nejsou.)</summary>
    public bool IsIn(BibleVersion version) => version.LastVerse(Chapter) is { } last && Verses.All(v => v <= last);

    /// <summary>Zápis pro uložení a porovnávání – stejný výběr má vždy stejný text.</summary>
    public string Code => Verses.Count == 0 ? Chapter.ToString() : $"{Chapter}:{string.Join(',', Ranges("-"))}";

    /// <summary>„Jan 3,16–18.20“, anglicky „John 3:16–18, 20“.</summary>
    public string Label
    {
        get
        {
            var chapter = string.Create(CultureInfo.InvariantCulture, $"{BibleBooks.Find(Chapter.Book)!.Name} {Chapter.Chapter}");
            return Verses.Count == 0 ? chapter : chapter + L.T(",", ":") + string.Join(L.T(".", ", "), Ranges("–"));
        }
    }

    private static bool TryVerse(string text, out int verse) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out verse);

    private IEnumerable<string> Ranges(string dash)
    {
        for (var i = 0; i < Verses.Count; i++)
        {
            var start = i;
            while (i + 1 < Verses.Count && Verses[i + 1] == Verses[i] + 1)
            {
                i++;
            }

            yield return start == i
                ? Verses[i].ToString(CultureInfo.InvariantCulture)
                : string.Create(CultureInfo.InvariantCulture, $"{Verses[start]}{dash}{Verses[i]}");
        }
    }
}
