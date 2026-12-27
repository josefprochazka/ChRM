using ChRM.Application.People;
using ChRM.Application.Schedule;

namespace ChRM.UnitTests.Schedule;

// Ukázka: čistá logika (parser tabulky ze sheetu) se testuje bez databáze, teoriemi s mnoha vstupy.
public sealed class ScheduleSheetParserTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    [Theory]
    [InlineData("Hugo + Iva + Jana", new[] { "Hugo", "Iva", "Jana" })]
    [InlineData("Bára a Cyril", new[] { "Bára", "Cyril" })]
    [InlineData("Adam K.", new[] { "Adam K." })]
    [InlineData("Eva, Dan; Ota", new[] { "Eva", "Dan", "Ota" })]
    [InlineData("Pavla & Radek", new[] { "Pavla", "Radek" })]
    public void Names_are_split_on_common_separators(string cell, string[] expected)
    {
        Assert.Equal(expected, ScheduleSheetParser.SplitNames(cell).Names);
    }

    [Fact]
    public void Prefix_like_older_kids_is_kept_as_note()
    {
        var result = ScheduleSheetParser.SplitNames("St: Dan");

        Assert.Equal(["Dan"], result.Names);
        Assert.NotNull(result.Note);
    }

    [Fact]
    public void Both_kids_groups_in_one_cell_are_read()
    {
        var result = ScheduleSheetParser.SplitNames("ML: Eva a Ota   ST: Dan");

        Assert.Equal(["Eva", "Ota", "Dan"], result.Names);
        Assert.Equal("ML: Eva a Ota   ST: Dan", result.Note);
    }

    [Fact]
    public void Nickname_wins_over_first_name()
    {
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        var matcher = new PersonNameMatcher([(first, "Jan", "Novák"), (second, "Jan Pavel", "Malý")]);
        Assert.Null(matcher.Match("Jan"));

        matcher.AddNickname(second, "Honza");
        matcher.AddNickname(second, "Jan");

        Assert.Equal(second, matcher.Match("honza"));
        Assert.Equal(second, matcher.Match("Jan"));
    }

    [Fact]
    public void Kids_group_labels_are_not_people()
    {
        var result = ScheduleSheetParser.SplitNames("St + Ml SPOJENÍ – Vánoční besídka");

        Assert.Empty(result.Names);
        Assert.Equal("St + Ml SPOJENÍ – Vánoční besídka", result.Note);
    }

    [Theory]
    [InlineData("2026-08-23", 2026, 8, 23)]
    [InlineData("23.8.2026", 2026, 8, 23)]
    [InlineData("23. 8. 2026", 2026, 8, 23)]
    public void Dates_in_common_formats_are_parsed(string value, int year, int month, int day)
    {
        Assert.Equal(new DateOnly(year, month, day), ScheduleSheetParser.ParseDate(value, Today));
    }

    [Fact]
    public void Date_without_year_is_taken_near_the_reference()
    {
        Assert.Equal(new DateOnly(2027, 1, 3), ScheduleSheetParser.ParseDate("3.1.", Today));
    }

    [Theory]
    [InlineData("")]
    [InlineData("písně")]
    public void Not_a_date_returns_null(string value)
    {
        Assert.Null(ScheduleSheetParser.ParseDate(value, Today));
    }

    [Fact]
    public void Headers_match_existing_columns_including_abbreviations()
    {
        var sermon = Guid.CreateVersion7();
        var storyOlder = Guid.CreateVersion7();
        var song = Guid.CreateVersion7();
        string[][] table =
        [
            ["Datum", "kázání", "Příběh St", "První píseň – Kdo je Bůh?", "Úklid"],
            ["2027-01-03", "Jan", "Noe", "Velký Bůh", "Eva"],
        ];

        var parsed = ScheduleSheetParser.Parse(table, [(sermon, "Kázání"), (storyOlder, "Příběh – starší"), (song, "První píseň")], Today);

        Assert.Equal(sermon, parsed.Columns[0].ExistingColumnId);
        Assert.Equal(storyOlder, parsed.Columns[1].ExistingColumnId);
        Assert.Equal(song, parsed.Columns[2].ExistingColumnId);
        Assert.Null(parsed.Columns[3].ExistingColumnId);
        Assert.Single(parsed.Rows);
    }

    [Fact]
    public void Person_matcher_finds_full_name_initial_and_unique_first_name()
    {
        var jan = Guid.CreateVersion7();
        var eva = Guid.CreateVersion7();
        var adam = Guid.CreateVersion7();
        var adam2 = Guid.CreateVersion7();
        var matcher = new PersonNameMatcher([
            (jan, "Jan", "Novák"), (eva, "Eva", "Malá"), (adam, "Adam", "Král"), (adam2, "Adam", "Beneš"),
        ]);

        Assert.Equal(jan, matcher.Match("jan novak"));
        Assert.Equal(eva, matcher.Match("Eva"));
        Assert.Equal(adam, matcher.Match("Adam K."));
        Assert.Null(matcher.Match("Adam")); // dva Adamové – nehádáme
        Assert.Null(matcher.Match("Neznámý"));
    }

    [Fact]
    public void Calendar_escapes_text_and_skips_declined_duties()
    {
        static MyDutyDto Duty(string column, bool declined) => new(
            new DateOnly(2027, 1, 3), null, Guid.CreateVersion7(), column, "sky", "Píseň; druhá, třetí", declined, false,
            [new PersonRefDto(Guid.CreateVersion7(), "Eva", "Malá"), new PersonRefDto(Guid.CreateVersion7(), "Barbora", "Nová", "Babu, Bára")]);

        var ics = CalendarWriter.Write("Kostel", [Duty("Kázání", false), Duty("Zvučení", true)], DateTimeOffset.UnixEpoch);

        Assert.Contains("SUMMARY:Kázání", ics, StringComparison.Ordinal);
        Assert.DoesNotContain("Zvučení", ics, StringComparison.Ordinal);
        Assert.Contains("Píseň\\; druhá\\, třetí", ics, StringComparison.Ordinal);
        Assert.Contains("Eva Malá\\, Babu", ics.Replace("\r\n ", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("Barbora", ics, StringComparison.Ordinal);
        Assert.Contains("DTSTART;VALUE=DATE:20270103", ics, StringComparison.Ordinal);
        Assert.All(ics.Split("\r\n"), line => Assert.True(System.Text.Encoding.UTF8.GetByteCount(line) <= 75));
    }
}
