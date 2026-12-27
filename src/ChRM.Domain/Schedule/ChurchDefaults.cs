using ChRM.Domain.Common;
using ChRM.Domain.Services;

namespace ChRM.Domain.Schedule;

/// <summary>
/// Výchozí nastavení nového kostela: služby (číselník) a sloupce rozpisu podle původního Google Sheetu
/// „Rozpis nedělních služeb“. Názvy jsou v jazyce zakladatele; admin je pak může libovolně upravit.
/// </summary>
public static class ChurchDefaults
{
    public static IReadOnlyList<ServiceTemplate> ServiceTypes() =>
    [
        new(WellKnownServices.Elder, L.T("Starší", "Elder"), "violet", ServiceKind.Leadership),
        new(WellKnownServices.Vicar, L.T("Vikář", "Vicar"), "amber", ServiceKind.Leadership),
        new(WellKnownServices.BandLeader, L.T("Vedoucí kapely", "Band leader"), "pink", ServiceKind.Leadership),
        new(WellKnownServices.GroupLeader, L.T("Vedoucí skupinky", "Group leader"), "teal"),
        new(WellKnownServices.ServiceLeader, L.T("Vedoucí služby", "Ministry leader"), "orange"),
        new(WellKnownServices.Musician, L.T("Hudebník", "Musician"), "sky"),
        new("vyznavac", L.T("Vyznavač", "Confession leader"), "rose"),
        new("detska-sluzba", L.T("Dětská služba", "Children's ministry"), "amber"),
        new("hlidac", L.T("Hlídač", "Child minder"), "teal"),
        new("chuva", L.T("Chůva", "Nanny"), "pink"),
        new("tlumocnik", L.T("Tlumočník", "Interpreter"), "lime"),
        new("technika", L.T("Zvukař / technika", "Sound / tech"), "slate"),
        new("vitac", L.T("Vítač", "Greeter"), "emerald"),
        new("kava", L.T("Káva", "Coffee"), "orange"),
    ];

    public sealed record ServiceTemplate(string Code, string Name, string Color, ServiceKind Kind = ServiceKind.Service);

    /// <summary>Sloupce rozpisu: název, popisek, barva, typ, štítek (případně druhý), ze kterého se vybírají lidé, samopřihlášení.</summary>
    public static IReadOnlyList<ColumnTemplate> ScheduleColumns() =>
    [
        new(L.T("Kázání", "Sermon"), null, "indigo", ScheduleColumnKind.People, WellKnownServices.Elder, false, WellKnownServices.Vicar, AllowOthers: true),
        new(L.T("Vedoucí kapely", "Worship leader"), null, "violet", ScheduleColumnKind.People, WellKnownServices.BandLeader, true),
        new(L.T("Vyznavač", "Confession"), null, "pink", ScheduleColumnKind.People, WellKnownServices.Musician, true),
        new(L.T("První píseň", "First song"), L.T("Kdo je Bůh?", "Who is God?"), "sky", ScheduleColumnKind.Text, null, false),
        new(L.T("Druhá píseň", "Second song"), L.T("Jaká je naděje?", "What is our hope?"), "sky", ScheduleColumnKind.Text, null, false),
        new(L.T("Písně po kázání", "Songs after sermon"), null, "sky", ScheduleColumnKind.Text, null, false),
        new(L.T("Hlídač a chůva", "Childcare"), L.T("St = starší, Ml = mladší", "older / younger kids"), "amber", ScheduleColumnKind.People, "hlidac", true, "chuva"),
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
        bool AllowSelfSignup,
        string? SecondServiceCode = null,
        bool AllowOthers = false);
}
