using ChRM.Application.Elders;
using ChRM.Domain.Common;
using ChRM.Domain.Elders;
using ChRM.Domain.People;

namespace ChRM.UnitTests.Elders;

public sealed class ElderSheetParserTests
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    private static readonly string[] AgendaHeader = ["", "Téma", "", "Komentáře", "Čas (min)", "Kdy začne?", "Hotovo", "Rozhodnutí"];
    private static readonly string[] PeopleHeader = ["Otazníky", "1. Stupeň", "2. Stupeň", "3. Stupeň", "", "Noví lidé", "Odpovědný", "Poznámky", "", "", "Ztracení"];
    private static readonly string[] TasksHeader = ["Datum", "Kdo", "Vyřešeno?", "Úkol", "Poznámky"];

    [Fact]
    public void Agenda_rows_become_meetings_with_evening_start_and_topics_for_later()
    {
        var sheet = Parse(agenda:
        [
            ["", "", "", "", "", "", "", "", "", "", "2025-2028"],
            ["2026-12-29", "Zamyšlení", "Jan", "", "5.0", "0.8333333333333334", "0", "", "", "", "Téma na příště"],
            ["2026-12-29", "Co se stalo?", "Všichni", "Neděle", "50.0", "0.8368", "1", "Rozhodnuto"],
            ["2026-12-29", "", "", "", "", "0.87", "0"], // prázdný předpřipravený řádek
            ["AKTUÁLNÍ"],
            ["28/10/2025"],
            ["2025-10-28", "", "Petr", "30000.0", "15.0", "0.2916666666666667", "0"],
            ["05/xx/2024", "Finance", "Petr"],
            ["2024-10-01", "Zamyšlení", "", "", "", "", "0", "", "", "xx/10/2024", "Zatoulané", "?"],
        ]);

        Assert.Equal([new DateOnly(2024, 10, 1), new DateOnly(2025, 10, 28), new DateOnly(2026, 12, 29)], sheet.Meetings.Select(m => m.Date));
        Assert.Equal([20 * 60, 19 * 60, 20 * 60], sheet.Meetings.Select(m => m.StartMinutes)); // 7:00 = 19:00
        Assert.Equal(
            [new("Zamyšlení", "Jan", null, 5, false, null), new("Co se stalo?", "Všichni", "Neděle", 50, true, "Rozhodnuto")],
            sheet.Meetings[2].Items);
        Assert.Equal("30000", Assert.Single(sheet.Meetings[1].Items).Comment);
        Assert.Equal(["Téma na příště"], sheet.Topics);
        Assert.Contains("05/xx/2024", Assert.Single(sheet.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public void People_tab_gives_three_groups()
    {
        var sheet = Parse(people:
        [
            ["Alfa", "Petr", "", "", "", "Beta Nová", "Jan", "Přišla v září", "", "", "Gama"],
            ["", "", "", "", "", "Delta"],
        ]);

        Assert.Equal(
            [
                new(ElderCaseKind.Question, "Alfa", null, "Petr", null, null, null),
                new(ElderCaseKind.Newcomer, "Beta Nová", "Jan", null, null, null, "Přišla v září"),
                new(ElderCaseKind.Lost, "Gama", null, null, null, null, null),
                new(ElderCaseKind.Newcomer, "Delta", null, null, null, null, null),
            ],
            sheet.Cases);
    }

    [Fact]
    public void Task_date_carries_on_and_loose_lines_belong_to_the_task_above()
    {
        var sheet = Parse(tasks:
        [
            ["7.7.2026", "Petr", "1", "Zavolat", "Volal"],
            ["", "", "0", "", "Ještě jednou"],
            ["", "Jan, Petr", "0", "Napsat"],
            ["", "", "0", "a poslat"],
            ["", "", "0"],
            ["14.7.2026", "", "0", "Bez člověka"],
        ]);

        Assert.Equal(
            [
                new(new DateOnly(2026, 7, 7), "Petr", "Zavolat", "Volal\nJeště jednou", true),
                new(new DateOnly(2026, 7, 7), "Jan, Petr", "Napsat\na poslat", null, false),
                new(new DateOnly(2026, 7, 14), null, "Bez člověka", null, false),
            ],
            sheet.Tasks);
    }

    [Fact]
    public void Other_sheet_is_refused()
    {
        Assert.Throws<DomainException>(() => ElderSheetParser.Parse([[["Datum", "Kázání"]]], Today));
    }

    [Fact]
    public void Names_prefer_elders_and_a_bare_first_name_never_links_the_person_we_talk_about()
    {
        var elder = NewPerson("Petr", "Starší");
        var other = NewPerson("Petr", "Jiný");
        var guest = NewPerson("Kamil", "Nový");
        var honza = NewPerson("Jan", "Dub");
        var names = new ElderNameResolver([elder, other, guest, honza], [elder.Id, honza.Id], new Dictionary<string, Guid> { ["Honza"] = honza.Id });

        Assert.Equal(new ElderWho(false, [elder.Id, honza.Id], null), names.Who("Petr, honza"));
        Assert.Equal(new ElderWho(false, [elder.Id], "Pepa"), names.Who("Petr & Pepa"));
        Assert.Equal(ElderWho.All, names.Who("Všichni"));
        Assert.Equal(["Pepa"], names.Unknown);

        Assert.Equal(new ElderWho(false, [], "Kamil"), names.Subject("Kamil"));
        Assert.Equal(new ElderWho(false, [guest.Id], null), names.Subject("Kamil Nový"));
        Assert.Equal(new ElderWho(false, [], "Gabča (od sousedů)"), names.Subject("Gabča (od sousedů)"));
    }

    private static Person NewPerson(string first, string last) =>
        Person.Create(first, last, null, MembershipStatus.Member, null, DateTimeOffset.UnixEpoch);

    private static ElderSheetParser.Sheet Parse(string[][]? agenda = null, string[][]? people = null, string[][]? tasks = null) =>
        ElderSheetParser.Parse([[AgendaHeader, .. agenda ?? []], [PeopleHeader, .. people ?? []], [TasksHeader, .. tasks ?? []]], Today);
}
