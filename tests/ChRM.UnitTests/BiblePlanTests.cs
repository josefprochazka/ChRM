using ChRM.Domain.Bible;
using ChRM.Domain.Common;
using ChRM.Infrastructure.Bible;

namespace ChRM.UnitTests;

public sealed class BiblePlanTests
{
    [Fact]
    public void Books_have_the_right_number_of_chapters()
    {
        Assert.Equal(66, BibleBooks.All.Count);
        Assert.Equal(260, BibleBooks.All.Where(b => b.IsNewTestament).Sum(b => b.Chapters));
        Assert.Equal(929, BibleBooks.All.Where(b => !b.IsNewTestament).Sum(b => b.Chapters));
    }

    [Theory]
    [InlineData(2026, 53, "2025-12-29", "2027-01-03")]
    [InlineData(2027, 52, "2027-01-04", "2028-01-02")]
    [InlineData(2028, 52, "2028-01-03", "2028-12-31")]
    [InlineData(2032, 53, "2031-12-29", "2033-01-02")]
    public void Plan_covers_the_whole_Bible_in_all_weeks_of_the_year(int year, int weeks, string from, string to)
    {
        var plan = ReadingPlan.For(year);

        Assert.Equal(weeks, plan.Count);
        Assert.Equal(DateOnly.Parse(from), plan[0].From);
        Assert.Equal(DateOnly.Parse(to), plan[^1].To);
        Assert.All(plan.Zip(plan.Skip(1)), pair => Assert.Equal(pair.First.To.AddDays(1), pair.Second.From));

        // Každá kapitola právě jednou, ve správném pořadí a v každém týdnu něco z obou zákonů.
        Assert.Equal(Chapters(true), plan.SelectMany(w => w.NewTestament));
        Assert.Equal(Chapters(false), plan.SelectMany(w => w.OldTestament));
        Assert.All(plan, w => Assert.True(w.NewTestament.Count > 0 && w.OldTestament.Count > 0));
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(2027)]
    public void Every_day_has_something_to_read(int year)
    {
        var days = ReadingPlan.For(year).SelectMany(w => w.Days).ToList();
        var first = ReadingPlan.For(year)[0].From;

        Assert.Equal(Enumerable.Range(0, days.Count).Select(first.AddDays), days.Select(d => d.Date));
        var lengths = days.Select(d => (d.Date, Verses: d.NewTestament.Concat(d.OldTestament).Sum(Verses))).ToList();
        Assert.True(lengths.TrueForAll(d => d.Verses > 0), "Prázdné dny: " + string.Join(", ", lengths.Where(d => d.Verses == 0).Select(d => d.Date)));
        Assert.True(lengths.Max(d => d.Verses) < 260, $"Nejdelší den: {lengths.MaxBy(d => d.Verses)}, průměr {lengths.Average(d => d.Verses)}");
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(2027)]
    public void Weeks_are_similarly_long(int year)
    {
        var lengths = ReadingPlan.For(year).Select(w => w.NewTestament.Concat(w.OldTestament).Sum(Verses)).ToList();

        Assert.True(lengths.Max() < lengths.Average() * 1.35, $"{lengths.Max()} / {lengths.Average()}");
        Assert.True(lengths.Min() > lengths.Average() * 0.65, $"{lengths.Min()} / {lengths.Average()}");
    }

    [Theory]
    [InlineData("2026-12-27", 2026, 52)]
    [InlineData("2027-01-03", 2026, 53)]
    [InlineData("2027-01-04", 2027, 1)]
    [InlineData("2024-12-30", 2025, 1)]
    public void Day_belongs_to_the_right_week(string day, int year, int week) =>
        Assert.Equal((year, week), ReadingPlan.WeekOf(DateOnly.Parse(day)));

    [Theory]
    [InlineData("JHN.3", "JHN.3", "Jan 3")]
    [InlineData("JHN.3:16-18", "JHN.3:16-18", "Jan 3,16–18")]
    [InlineData("JHN.3:20,16-17,18", "JHN.3:16-18,20", "Jan 3,16–18.20")]
    public void Passage_is_normalized(string text, string code, string label)
    {
        var passage = BiblePassage.Parse(text)!;

        Assert.Equal(code, passage.Code);
        System.Globalization.CultureInfo.CurrentUICulture = new("cs");
        Assert.Equal(label, passage.Label);
    }

    [Theory]
    [InlineData("JHN.1;JHN.2;JHN.3;JHN.4", "Jan 1–4")]
    [InlineData("JHN.1;JHN.2;JHN.3:16;JHN.4", "Jan 1–2; Jan 3,16; Jan 4")]
    [InlineData("LUK.24;JHN.1;JHN.3", "Lukáš 24; Jan 1; Jan 3")]
    public void Whole_chapters_in_a_row_are_joined_in_the_label(string codes, string label)
    {
        System.Globalization.CultureInfo.CurrentUICulture = new("cs");
        Assert.Equal(label, BiblePassage.LabelOf([.. codes.Split(';').Select(c => BiblePassage.Parse(c)!)]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("JHN")]
    [InlineData("XXX.1")]
    [InlineData("JHN.22")]
    [InlineData("JHN.3:0")]
    [InlineData("JHN.3:16-999999999")]
    [InlineData("JHN.3:18-16")]
    [InlineData("JHN.3:16:17")]
    public void Nonsense_passage_is_rejected(string text) => Assert.Null(BiblePassage.Parse(text));

    [Fact]
    public void Every_Bible_has_all_chapters_and_its_own_plan_covers_them_once()
    {
        foreach (var version in BibleVersions.All)
        {
            Assert.Equal(1189, BibleBooks.All.Sum(b => version.ChaptersOf(b.Id)));
            var plan = ReadingPlan.For(2027, version).SelectMany(w => w.NewTestament.Concat(w.OldTestament)).ToList();
            Assert.Equal(1189, plan.Distinct().Count());
            Assert.Equal(1189, plan.Count);
            Assert.All(plan, c => Assert.True(version.Has(c)));
        }
    }

    [Theory]
    [InlineData("csp", "PSA", 51, 21)]
    [InlineData("eng_kjv", "PSA", 51, 19)]
    [InlineData("csp", "JOL", 4, 21)]
    [InlineData("eng_kjv", "JOL", 4, null)]
    [InlineData("ces_bible", "MAL", 4, null)]
    [InlineData("ces_bkr", "MAL", 4, 6)]
    [InlineData("csp", "NEH", 7, 72)]
    [InlineData("ces_bible", "NEH", 7, 73)]
    [InlineData("ces_bkr", "NEH", 4, 23)]
    [InlineData("ces_bible", "JHN", 5, 47)]
    public void Chapters_have_the_numbering_of_their_Bible(string version, string book, int chapter, int? last) =>
        Assert.Equal(last, BibleVersions.Find(version)!.LastVerse(new ChapterRef(book, chapter)));

    [Fact]
    public void Csp_verses_take_the_text_of_the_same_verse_in_the_other_translation()
    {
        var nehemiah = new ChapterRef("NEH", 7);
        Assert.Equal([(nehemiah, 70)], CspText.SourceOf(nehemiah, 69).Sources);
        Assert.Equal([(nehemiah, 67), (nehemiah, 68)], CspText.SourceOf(nehemiah, 67).Sources);
        Assert.Equal([(new ChapterRef("JHN", 8), 1)], CspText.SourceOf(new ChapterRef("JHN", 7), 53).Sources);
        Assert.Equal("ces_bkr", CspText.SourceOf(new ChapterRef("MAT", 17), 21).Translation);
        Assert.Equal("ces_bible", CspText.SourceOf(new ChapterRef("JHN", 3), 16).Translation);
    }

    private static IEnumerable<ChapterRef> Chapters(bool newTestament) =>
        BibleBooks.All.Where(b => b.IsNewTestament == newTestament).SelectMany(b => Enumerable.Range(1, b.Chapters).Select(c => new ChapterRef(b.Id, c)));

    private static int Verses(ChapterRef chapter) => BibleBooks.Find(chapter.Book)!.Verses[chapter.Chapter - 1];
}
