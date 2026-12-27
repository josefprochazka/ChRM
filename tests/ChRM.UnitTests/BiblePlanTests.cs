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
    [InlineData("")]
    [InlineData("XXX.1")]
    [InlineData("JHN.22")]
    [InlineData("JHN.3:0")]
    [InlineData("JHN.3:16-999999999")]
    [InlineData("JHN.3:18-16")]
    [InlineData("JHN.3:16:17")]
    public void Nonsense_passage_is_rejected(string text) => Assert.Null(BiblePassage.Parse(text));

    [Fact]
    public void Differently_numbered_chapters_are_found_in_other_translations()
    {
        Assert.Equal([(3, 1, int.MaxValue, 0)], HelloAoBibleText.Locate("ces_bible", new ChapterRef("JOL", 3)));
        Assert.Equal([(2, 28, 32, -27)], HelloAoBibleText.Locate("BSB", new ChapterRef("JOL", 3)));
        Assert.Equal([(3, 1, 18, 0), (4, 1, 6, 18)], HelloAoBibleText.Locate("ces_bkr", new ChapterRef("MAL", 3)));
    }

    private static IEnumerable<ChapterRef> Chapters(bool newTestament) =>
        BibleBooks.All.Where(b => b.IsNewTestament == newTestament).SelectMany(b => Enumerable.Range(1, b.Chapters).Select(c => new ChapterRef(b.Id, c)));

    private static int Verses(ChapterRef chapter) => BibleBooks.Find(chapter.Book)!.Verses[chapter.Chapter - 1];
}
