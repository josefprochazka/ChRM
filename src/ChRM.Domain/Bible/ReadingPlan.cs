using System.Globalization;

namespace ChRM.Domain.Bible;

/// <summary>Co se čte jeden den. Dny jsou jen jemnější dělení týdne, takže odškrtnuté kapitoly platí pro čtení po dnech i po týdnech.</summary>
public sealed record PlanDay(DateOnly Date, IReadOnlyList<ChapterRef> NewTestament, IReadOnlyList<ChapterRef> OldTestament);

public sealed record PlanWeek(int Number, IReadOnlyList<PlanDay> Days)
{
    public DateOnly From => Days[0].Date;

    public DateOnly To => Days[^1].Date;

    public IReadOnlyList<ChapterRef> NewTestament { get; } = [.. Days.SelectMany(d => d.NewTestament)];

    public IReadOnlyList<ChapterRef> OldTestament { get; } = [.. Days.SelectMany(d => d.OldTestament)];
}

/// <summary>Kapitola, v adresách a databázi jako „MAT.5“.</summary>
public readonly record struct ChapterRef(string Book, int Chapter)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Book}.{Chapter}");

    public static bool TryParse(string? text, out ChapterRef chapter)
    {
        chapter = default;
        var parts = text?.Split('.');
        if (parts is not { Length: 2 } || BibleBooks.Find(parts[0]) is not { } book
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        // Stačí, když kapitola je aspoň v jedné Bibli; jestli je v té zvolené, říká BibleVersion.Has.
        chapter = new ChapterRef(book.Id, number);
        return BibleVersions.All.Any(v => v.Has(new ChapterRef(book.Id, number)));
    }
}

/// <summary>
/// Celá Bible za rok, Nový a Starý zákon souběžně. Rok má podle kalendáře 52 nebo 53 týdnů (ISO 8601), plán se proto
/// rozdělí vždy na tolik týdnů, kolik jich ten rok opravdu má, a podle délky textu, aby byly týdny podobně dlouhé.
/// </summary>
public static class ReadingPlan
{
    // Ukázka: vestavěný ISOWeek (.NET) – kolik má rok týdnů a kdy který začíná, bez vlastního počítání.
    public static IReadOnlyList<PlanWeek> For(int year)
    {
        var weeks = ISOWeek.GetWeeksInYear(year);
        var newTestament = Split(ChaptersOf(newTestament: true), weeks);
        var oldTestament = Split(ChaptersOf(newTestament: false), weeks);
        return [.. Enumerable.Range(1, weeks).Select(week =>
        {
            var monday = DateOnly.FromDateTime(ISOWeek.ToDateTime(year, week, DayOfWeek.Monday));
            var newDays = Split(newTestament[week - 1], 7);
            var oldDays = Split(oldTestament[week - 1], 7);
            return new PlanWeek(week, [.. Enumerable.Range(0, 7).Select(day => new PlanDay(monday.AddDays(day), newDays[day], oldDays[day]))]);
        })];
    }

    /// <summary>Stejný plán v číslování jiné Bible: týdny zůstávají, jen Jóel a Malachiáš mají jinak rozdělené kapitoly.</summary>
    public static IReadOnlyList<PlanWeek> For(int year, BibleVersion version)
    {
        var seen = new HashSet<ChapterRef>();
        List<ChapterRef> Renumber(IEnumerable<ChapterRef> chapters) =>
            [.. chapters.SelectMany(BibleVersions.Bible21.PiecesOf).Select(version.ChapterOf).Where(seen.Add)];
        return [.. For(year).Select(w => new PlanWeek(
            w.Number, [.. w.Days.Select(d => d with { NewTestament = Renumber(d.NewTestament), OldTestament = Renumber(d.OldTestament) })]))];
    }

    /// <summary>Rok a týden, do kterého den patří (1. ledna může být ještě v posledním týdnu minulého roku).</summary>
    public static (int Year, int Week) WeekOf(DateOnly day)
    {
        var date = day.ToDateTime(TimeOnly.MinValue);
        return (ISOWeek.GetYear(date), ISOWeek.GetWeekOfYear(date));
    }

    private static IEnumerable<ChapterRef> ChaptersOf(bool newTestament) =>
        BibleBooks.All.Where(b => b.IsNewTestament == newTestament).SelectMany(b => Enumerable.Range(1, b.Chapters).Select(c => new ChapterRef(b.Id, c)));

    /// <summary>Rozdělí kapitoly po řadě na podobně dlouhé díly (podle počtu veršů).</summary>
    private static List<List<ChapterRef>> Split(IEnumerable<ChapterRef> source, int parts)
    {
        var chapters = source.Select(c => (Ref: c, Verses: BibleBooks.Find(c.Book)!.Verses[c.Chapter - 1])).ToList();
        double total = chapters.Sum(c => c.Verses);
        var result = Enumerable.Range(0, parts).Select(_ => new List<ChapterRef>()).ToList();
        var before = 0;
        foreach (var (chapter, verses) in chapters)
        {
            // Kapitola patří do dílu, do kterého spadá její prostředek.
            result[(int)((before + (verses / 2.0)) / total * parts)].Add(chapter);
            before += verses;
        }

        return result;
    }
}
