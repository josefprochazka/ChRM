using ChRM.Domain.Common;

namespace ChRM.Domain.Schedule;

/// <summary>
/// Výchozí nastavení nového kostela: služby (číselník) a sloupce rozpisu podle původního Google Sheetu
/// „Rozpis nedělních služeb“. Názvy jsou v jazyce zakladatele; admin je pak může libovolně upravit.
/// </summary>
public static class ChurchDefaults
{
    public static IReadOnlyList<(string Code, string Name)> ServiceTypes() =>
    [
        ("kazatel", L.T("Kazatel", "Preacher")),
        ("hudebnik", L.T("Hudebník", "Musician")),
        ("vyznavac", L.T("Vyznavač", "Confession leader")),
        ("detska-sluzba", L.T("Dětská služba", "Children's ministry")),
        ("tlumocnik", L.T("Tlumočník", "Interpreter")),
        ("technika", L.T("Zvukař / technika", "Sound / tech")),
        ("vitac", L.T("Vítač", "Greeter")),
        ("kava", L.T("Káva", "Coffee")),
    ];

    /// <summary>Sloupce rozpisu: název, popisek, barva, typ, kód navázané služby, samopřihlášení.</summary>
    public static IReadOnlyList<ColumnTemplate> ScheduleColumns() =>
    [
        new(L.T("Kázání", "Sermon"), null, "indigo", ScheduleColumnKind.People, "kazatel", false),
        new(L.T("Vedoucí kapely", "Worship leader"), null, "violet", ScheduleColumnKind.People, "hudebnik", true),
        new(L.T("Vyznavač", "Confession"), null, "pink", ScheduleColumnKind.People, "vyznavac", true),
        new(L.T("První píseň", "First song"), L.T("Kdo je Bůh?", "Who is God?"), "sky", ScheduleColumnKind.Text, null, false),
        new(L.T("Druhá píseň", "Second song"), L.T("Jaká je naděje?", "What is our hope?"), "sky", ScheduleColumnKind.Text, null, false),
        new(L.T("Písně po kázání", "Songs after sermon"), null, "sky", ScheduleColumnKind.Text, null, false),
        new(L.T("Hlídač a chůva", "Childcare"), L.T("St = starší, Ml = mladší", "older / younger kids"), "amber", ScheduleColumnKind.People, "detska-sluzba", true),
        new(L.T("Příběh – starší", "Story – older kids"), null, "orange", ScheduleColumnKind.Text, null, false),
        new(L.T("Příběh – mladší", "Story – younger kids"), null, "orange", ScheduleColumnKind.Text, null, false),
        new(L.T("Tlumočení", "Interpreting"), null, "teal", ScheduleColumnKind.People, "tlumocnik", true),
        new(L.T("Zvučení", "Sound"), null, "slate", ScheduleColumnKind.People, "technika", true),
        new(L.T("Vítači", "Greeters"), null, "emerald", ScheduleColumnKind.People, "vitac", true),
    ];

    public sealed record ColumnTemplate(
        string Name,
        string? Hint,
        string Color,
        ScheduleColumnKind Kind,
        string? ServiceCode,
        bool AllowSelfSignup);
}
