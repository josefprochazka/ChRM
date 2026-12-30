using ChRM.Domain.Common;
using System.Collections.Frozen;
using System.Globalization;

namespace ChRM.Domain.Bible;

/// <param name="Id">Kód knihy podle USFM (GEN, MAT…) – stejný používá zdroj biblického textu.</param>
/// <param name="Verses">Číslo posledního verše v kapitolách; index 0 = 1. kapitola.</param>
public sealed record BibleBook(string Id, string Abbreviation, string NameCs, string NameEn, bool IsNewTestament, IReadOnlyList<int> Verses)
{
    public string Name => L.T(NameCs, NameEn);

    public int Chapters => Verses.Count;
}

/// <summary>Knihy, kapitoly a počty veršů podle českého číslování (Bible, překlad 21. století).</summary>
public static class BibleBooks
{
    // kód|zkratka|česky|anglicky|počty veršů v kapitolách
    private const string Data = """
        GEN|Gn|Genesis|Genesis|31,25,24,26,32,22,24,22,29,32,32,20,18,24,21,16,27,33,38,18,34,24,20,67,34,35,46,22,35,43,54,33,20,31,29,43,36,30,23,23,57,38,34,34,28,34,31,22,33,26
        EXO|Ex|Exodus|Exodus|22,25,22,31,23,30,29,28,35,29,10,51,22,31,27,36,16,27,25,26,37,30,33,18,40,37,21,43,46,38,18,35,23,35,35,38,29,31,43,38
        LEV|Lv|Leviticus|Leviticus|17,16,17,35,26,23,38,36,24,20,47,8,59,57,33,34,16,30,37,27,24,33,44,23,55,46,34
        NUM|Nm|Numeri|Numbers|54,34,51,49,31,27,89,26,23,36,35,16,33,45,41,35,28,32,22,29,35,41,30,25,18,65,23,31,39,17,54,42,56,29,34,13
        DEU|Dt|Deuteronomium|Deuteronomy|46,37,29,49,33,25,26,20,29,22,32,31,19,29,23,22,20,22,21,20,23,29,26,22,19,19,26,69,28,20,30,52,29,12
        JOS|Joz|Jozue|Joshua|18,24,17,24,15,27,26,35,27,43,23,24,33,15,63,10,18,28,51,9,45,34,16,33
        JDG|Sd|Soudců|Judges|36,23,31,24,31,40,25,35,57,18,40,15,25,20,20,31,13,31,30,48,25
        RUT|Rt|Rút|Ruth|22,23,18,22
        1SA|1 S|1. Samuelova|1 Samuel|28,36,21,22,12,21,17,22,27,27,15,25,23,52,35,23,58,30,24,42,16,23,28,23,44,25,12,25,11,31,13
        2SA|2 S|2. Samuelova|2 Samuel|27,32,39,12,25,23,29,18,13,19,27,31,39,33,37,23,29,32,44,26,22,51,39,25
        1KI|1 Kr|1. Královská|1 Kings|53,46,28,20,32,38,51,66,28,29,43,33,34,31,34,34,24,46,21,43,29,54
        2KI|2 Kr|2. Královská|2 Kings|18,25,27,44,27,33,20,29,37,36,20,22,25,29,38,20,41,37,37,21,26,20,37,20,30
        1CH|1 Pa|1. Paralipomenon|1 Chronicles|54,55,24,43,41,66,40,40,44,14,47,41,14,17,29,43,27,17,19,8,30,19,32,31,31,32,34,21,30
        2CH|2 Pa|2. Paralipomenon|2 Chronicles|18,17,17,22,14,42,22,18,31,19,23,16,23,14,19,14,19,34,11,37,20,12,21,27,28,23,9,28,36,27,21,33,25,33,27,23
        EZR|Ezd|Ezdráš|Ezra|11,70,13,24,17,22,28,36,15,44
        NEH|Neh|Nehemjáš|Nehemiah|11,20,38,17,19,19,73,18,37,40,36,47,31
        EST|Est|Ester|Esther|22,23,15,17,14,14,10,17,32,3
        JOB|Jb|Job|Job|22,13,26,21,27,30,21,22,35,22,20,25,28,22,35,22,16,21,29,29,34,30,17,25,6,14,23,28,25,31,41,22,33,37,16,33,24,41,30,32,26,17
        PSA|Ž|Žalmy|Psalms|6,12,9,9,13,11,18,10,21,18,7,9,6,7,5,11,15,51,15,10,14,32,6,10,22,12,14,9,11,13,25,11,22,23,28,13,40,23,14,18,14,12,5,27,18,12,10,15,21,23,21,11,7,9,24,14,12,12,18,14,9,13,12,11,14,20,8,36,37,6,24,20,28,23,11,13,21,72,13,20,17,8,19,13,14,17,7,19,53,17,16,16,5,23,11,13,12,9,9,5,8,29,22,35,45,48,43,14,31,7,10,10,9,8,18,19,2,29,176,7,8,9,4,8,5,6,5,6,8,8,3,18,3,3,21,26,9,8,24,14,10,8,12,15,21,10,20,14,9,6
        PRO|Př|Přísloví|Proverbs|33,22,35,27,23,35,27,36,18,32,31,28,25,35,33,33,28,24,29,30,31,29,35,34,28,28,27,28,27,33,31
        ECC|Kaz|Kazatel|Ecclesiastes|18,26,22,17,19,12,29,17,18,20,10,14
        SNG|Pís|Píseň písní|Song of Solomon|17,17,11,16,16,12,14,14
        ISA|Iz|Izajáš|Isaiah|31,22,26,6,30,13,25,23,20,34,16,6,22,32,9,14,14,7,25,6,17,25,18,23,12,21,13,29,24,33,9,20,24,17,10,22,38,22,8,31,29,25,28,28,25,13,15,22,26,11,23,15,12,17,13,12,21,14,21,22,11,12,19,11,25,24
        JER|Jer|Jeremjáš|Jeremiah|19,37,25,31,31,30,34,23,25,25,23,17,27,22,21,21,27,23,15,18,14,30,40,10,38,24,22,17,32,24,40,44,26,22,19,32,21,28,18,16,18,22,13,30,5,28,7,47,39,46,64,34
        LAM|Pl|Pláč|Lamentations|22,22,66,22,22
        EZK|Ez|Ezechiel|Ezekiel|28,10,27,17,17,14,27,18,11,22,25,28,23,23,8,63,24,32,14,44,37,31,49,27,17,21,36,26,21,26,18,32,33,31,15,38,28,23,29,49,26,20,27,31,25,24,23,35
        DAN|Dan|Daniel|Daniel|21,49,33,34,30,29,28,27,27,21,45,13
        HOS|Oz|Ozeáš|Hosea|9,25,5,19,15,11,16,14,17,15,11,15,15,10
        JOL|Jl|Jóel|Joel|20,27,5,21
        AMO|Am|Ámos|Amos|15,16,15,13,27,14,17,14,15
        OBA|Abd|Abdijáš|Obadiah|21
        JON|Jon|Jonáš|Jonah|16,11,10,11
        MIC|Mi|Micheáš|Micah|16,13,12,14,14,16,20
        NAM|Na|Nahum|Nahum|14,14,19
        HAB|Hab|Abakuk|Habakkuk|17,20,19
        ZEP|Sf|Sofonjáš|Zephaniah|18,15,20
        HAG|Ag|Ageus|Haggai|15,23
        ZEC|Za|Zacharjáš|Zechariah|17,17,10,14,11,15,14,23,17,12,17,14,9,21
        MAL|Mal|Malachiáš|Malachi|14,17,24
        MAT|Mt|Matouš|Matthew|25,23,17,25,48,34,29,34,38,42,30,50,58,36,39,28,27,35,30,34,46,46,39,51,46,75,66,20
        MRK|Mk|Marek|Mark|45,28,35,41,43,56,37,38,50,52,33,44,37,72,47,20
        LUK|Lk|Lukáš|Luke|80,52,38,44,39,49,50,56,62,42,54,59,35,35,32,31,37,43,48,47,38,71,56,53
        JHN|J|Jan|John|51,25,36,54,47,71,52,59,41,42,57,50,38,31,27,33,26,40,42,31,25
        ACT|Sk|Skutky apoštolů|Acts|26,47,26,37,42,15,60,40,43,48,30,25,52,28,41,40,34,28,40,38,40,30,35,27,27,32,44,31
        ROM|Ř|Římanům|Romans|32,29,31,25,21,23,25,39,33,21,36,21,14,23,33,27
        1CO|1 K|1. Korintským|1 Corinthians|31,16,23,21,13,20,40,13,27,33,34,31,13,40,58,24
        2CO|2 K|2. Korintským|2 Corinthians|24,17,18,18,21,18,16,24,15,18,33,21,13
        GAL|Ga|Galatským|Galatians|24,21,29,31,26,18
        EPH|Ef|Efezským|Ephesians|23,22,21,32,33,24
        PHP|Fp|Filipským|Philippians|30,30,21,23
        COL|Ko|Koloským|Colossians|29,23,25,18
        1TH|1 Te|1. Tesalonickým|1 Thessalonians|10,20,13,18,28
        2TH|2 Te|2. Tesalonickým|2 Thessalonians|12,17,18
        1TI|1 Tm|1. Timoteovi|1 Timothy|20,15,16,16,25,21
        2TI|2 Tm|2. Timoteovi|2 Timothy|18,26,17,22
        TIT|Tt|Titovi|Titus|16,15,15
        PHM|Fm|Filemonovi|Philemon|25
        HEB|Žd|Židům|Hebrews|14,18,19,16,14,20,28,13,28,39,40,29,25
        JAS|Jk|Jakubův|James|27,26,18,17,20
        1PE|1 P|1. Petrův|1 Peter|25,25,22,19,14
        2PE|2 P|2. Petrův|2 Peter|21,22,18
        1JN|1 J|1. Janův|1 John|10,29,24,21,21
        2JN|2 J|2. Janův|2 John|13
        3JN|3 J|3. Janův|3 John|15
        JUD|Ju|Judův|Jude|25
        REV|Zj|Zjevení|Revelation|20,29,22,11,14,17,17,13,21,11,19,18,18,20,8,21,18,24,21,15,27,21
        """;

    public static IReadOnlyList<BibleBook> All { get; } = Parse();

    private static readonly FrozenDictionary<string, BibleBook> ById = All.ToFrozenDictionary(b => b.Id, StringComparer.Ordinal);

    public static BibleBook? Find(string id) => ById.GetValueOrDefault(id);

    private static List<BibleBook> Parse()
    {
        var books = new List<BibleBook>();
        foreach (var line in Data.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split('|');
            var isNew = parts[0] == "MAT" || (books.Count > 0 && books[^1].IsNewTestament);
            books.Add(new BibleBook(parts[0], parts[1], parts[2], parts[3], isNew, [.. parts[4].Split(',').Select(n => int.Parse(n, CultureInfo.InvariantCulture))]));
        }

        return books;
    }
}
