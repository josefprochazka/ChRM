using System.Collections.Frozen;
using System.Globalization;

namespace ChRM.Domain.Bible;

/// <summary>
/// Jedna Bible a její číslování. Kapitoly i verše se mezi překlady liší (Žalm 51 má v ČSP 21 veršů, v KJV 19; Jóel 4 v KJV není),
/// proto každý odkaz platí jen spolu s Biblí, ve které vznikl.
/// </summary>
public sealed class BibleVersion
{
    private readonly FrozenDictionary<string, IReadOnlyList<int>> _changed;

    internal BibleVersion(string id, string name, string differences = "")
    {
        Id = id;
        Name = name;
        _changed = Apply(differences);
        Joel = ChaptersOf("JOL") == 3 ? [["JOL.1"], ["JOL.2", "JOL.3"], ["JOL.4"]] : [["JOL.1"], ["JOL.2"], ["JOL.3"], ["JOL.4"]];
        Malachi = ChaptersOf("MAL") == 3 ? [["MAL.1"], ["MAL.2"], ["MAL.3", "MAL.4"]] : [["MAL.1"], ["MAL.2"], ["MAL.3"], ["MAL.4"]];
    }

    public string Id { get; }

    public string Name { get; }

    private string[][] Joel { get; }

    private string[][] Malachi { get; }

    public int ChaptersOf(string book) => Of(book).Count;

    /// <summary>Číslo posledního verše; null, když kapitola v téhle Bibli není.</summary>
    public int? LastVerse(ChapterRef chapter) => Has(chapter) ? Of(chapter.Book)[chapter.Chapter - 1] : null;

    public bool Has(ChapterRef chapter) => chapter.Chapter >= 1 && chapter.Chapter <= Of(chapter.Book).Count;

    /// <summary>
    /// Jóel a Malachiáš mají v různých Biblích různě rozdělené kapitoly. Přečtené se proto ukládá po nejmenších společných kouscích
    /// (Jóel 4, Malachiáš 4), aby po přepnutí Bible zůstalo odškrtnuté to, co člověk opravdu četl.
    /// </summary>
    public IReadOnlyList<string> PiecesOf(ChapterRef chapter) => chapter.Book switch
    {
        "JOL" => Joel[chapter.Chapter - 1],
        "MAL" => Malachi[chapter.Chapter - 1],
        _ => [chapter.ToString()],
    };

    /// <summary>Kapitola téhle Bible, do které kousek patří.</summary>
    public ChapterRef ChapterOf(string piece)
    {
        var parts = piece.Split('.');
        var number = parts[0] switch
        {
            "JOL" => Array.FindIndex(Joel, c => c.Contains(piece)) + 1,
            "MAL" => Array.FindIndex(Malachi, c => c.Contains(piece)) + 1,
            _ => int.Parse(parts[1], CultureInfo.InvariantCulture),
        };
        return new ChapterRef(parts[0], number);
    }

    private IReadOnlyList<int> Of(string book) => _changed.GetValueOrDefault(book) ?? BibleBooks.Find(book)?.Verses ?? [];

    // „JOL 2=32,3=21,4=0“ – kapitola 0 veršů = v téhle Bibli není.
    private static FrozenDictionary<string, IReadOnlyList<int>> Apply(string differences)
    {
        var result = new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal);
        foreach (var line in differences.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var book = line[..3];
            var chapters = BibleBooks.Find(book)!.Verses.ToList();
            foreach (var change in line[4..].Split(','))
            {
                var pair = change.Split('=');
                var (chapter, last) = (int.Parse(pair[0], CultureInfo.InvariantCulture), int.Parse(pair[1], CultureInfo.InvariantCulture));
                if (chapter > chapters.Count)
                {
                    chapters.Add(last);
                }
                else
                {
                    chapters[chapter - 1] = last;
                }
            }

            result[book] = [.. chapters.Where(last => last > 0)];
        }

        return result.ToFrozenDictionary(StringComparer.Ordinal);
    }
}

/// <summary>Bible na výběr. Čísla veršů jsou odečtená z celých textů (ČSP z modulu CrossWire, ostatní z bible.helloao.org), zapsané jsou jen rozdíly proti Bible21.</summary>
public static class BibleVersions
{
    private const string CspDifferences = """
        NUM 25=19
        2CH 28=27
        NEH 7=72
        JOB 31=40
        JHN 7=53
        """;

    private const string KraliceDifferences = """
        GEN 31=55,32=32
        EXO 2=24,7=25,8=32,21=36,22=31
        LEV 5=19,6=30
        NUM 12=15,13=34,16=50,17=13
        DEU 12=32,13=18,22=30,23=25,28=68,29=29
        1SA 20=43,21=15
        2SA 18=33,19=43
        1KI 4=34,5=18
        2KI 11=21,12=21
        1CH 5=26,6=81,12=40
        2CH 1=17,2=18,13=22,14=15,28=27
        NEH 3=32,4=23,9=38,10=39
        JOB 36=34,37=23,39=35,40=28,41=25
        ECC 4=16,5=20,7=30
        SNG 5=17,7=13
        ISA 8=22,9=21,64=12
        JER 8=22,9=26
        EZK 20=49,21=32
        DAN 5=31,6=28
        HOS 1=11,2=23,11=12,12=14,13=16,14=9
        JOL 2=32,3=21,4=0
        MIC 4=13,5=15
        NAM 1=15,2=13
        HAG 1=14,2=24
        ZEC 1=21,2=13
        MAL 3=18,4=6
        JHN 1=52,7=53
        """;

    // KJV i BSB číslují stejně.
    private const string EnglishDifferences = """
        GEN 31=55,32=32
        EXO 7=25,8=32,21=36,22=31
        LEV 5=19,6=30
        NUM 16=50,17=13,29=40,30=16
        DEU 12=32,13=18,22=30,23=25,28=68,29=29
        1SA 21=15,23=29,24=22
        2SA 18=33,19=43
        1KI 4=34,5=18,22=53
        2KI 11=21,12=21
        1CH 5=26,6=81,12=40
        2CH 1=17,2=18,13=22,14=15,28=27
        NEH 3=32,4=23,9=38,10=39
        JOB 31=40,40=24,41=34
        PSA 3=8,4=8,5=12,6=10,7=17,8=9,9=20,12=8,18=50,19=14,20=9,21=13,22=31,30=12,31=24,34=22,36=12,38=22,39=13,40=17,41=13,42=11,44=26,45=17,46=11,47=9,48=14,49=20,51=19,52=9,53=6,54=7,55=23,56=13,57=11,58=11,59=17,60=12,61=8,62=12,63=11,64=10,65=13,67=7,68=35,69=36,70=5,75=10,76=12,77=20,80=19,81=16,83=18,84=12,85=13,88=18,89=52,92=15,102=28,108=13,140=13,142=7
        ECC 4=16,5=20
        SNG 6=13,7=13
        ISA 8=22,9=21,64=12
        JER 8=22,9=26
        EZK 20=49,21=32
        DAN 3=30,4=37,5=31,6=28
        HOS 1=11,2=23,11=12,12=14,13=16,14=9
        JOL 2=32,3=21,4=0
        JON 1=17,2=10
        MIC 4=13,5=15
        NAM 1=15,2=13
        ZEC 1=21,2=13
        MAL 3=18,4=6
        JHN 7=53
        ACT 19=41
        2CO 13=14
        3JN 1=14
        REV 12=17
        """;

    public static BibleVersion Bible21 { get; } = new("ces_bible", "Bible21");

    /// <summary>Český studijní překlad: číslování má vlastní, text volně dostupný není, ukazuje se jiný překlad.</summary>
    public static BibleVersion Csp { get; } = new("csp", "ČSP", CspDifferences);

    public static BibleVersion Kralice { get; } = new("ces_bkr", "Kralická", KraliceDifferences);

    public static BibleVersion Kjv { get; } = new("eng_kjv", "KJV", EnglishDifferences);

    public static BibleVersion Bsb { get; } = new("BSB", "BSB", EnglishDifferences);

    public static IReadOnlyList<BibleVersion> All { get; } = [Csp, Bible21, Kralice, Kjv, Bsb];

    public static BibleVersion? Find(string? id) => All.FirstOrDefault(v => v.Id == id);
}
