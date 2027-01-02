namespace ChRM.Application.Authorization;

/// <summary>
/// Oprávnění = co smí uživatel v kostele dělat. Endpointy kontrolují oprávnění, ne role –
/// nový modul jen přidá konstantu a mapování v <see cref="RolePermissions"/>.
/// </summary>
public static class Permissions
{
    /// <summary>Seznam lidí: jméno, příjmení, štítek, služby.</summary>
    public const string PeopleDirectory = "people.directory";

    /// <summary>Detail osoby, e-mail, telefon, pokročilé filtry, noví příchozí.</summary>
    public const string PeopleDetails = "people.details";

    /// <summary>Přidávání, úpravy a odebírání lidí, přidělování služeb.</summary>
    public const string PeopleManage = "people.manage";

    /// <summary>Opakovaný import lidí z CSV.</summary>
    public const string PeopleImport = "people.import";

    /// <summary>Skupinky: kdo je ve které a kdo ji vede (jen jména, bez docházky).</summary>
    public const string GroupsRead = "groups.read";

    /// <summary>Zakládání a úpravy všech skupinek, docházka všude.</summary>
    public const string GroupsManage = "groups.manage";

    /// <summary>Docházka skupinek, které člověk vede. Členy smí měnit každý vedoucí skupinky i bez něj.</summary>
    public const string GroupsLead = "groups.lead";

    /// <summary>Poznámky ke všem lidem (bez něj jen u lidí, kterým se člověk věnuje).</summary>
    public const string NotesReadAll = "notes.all";

    /// <summary>Přiřazování „kdo se komu věnuje“.</summary>
    public const string CareManage = "care.manage";

    /// <summary>Číselník služeb.</summary>
    public const string ServiceTypesManage = "servicetypes.manage";

    /// <summary>Přístupy, role, pozvánky a žádosti o vstup.</summary>
    public const string AccessManage = "access.manage";

    /// <summary>Auditní záznam.</summary>
    public const string AuditRead = "audit.read";

    /// <summary>Rozpis služeb – čtení (každý člen).</summary>
    public const string ScheduleRead = "schedule.read";

    /// <summary>Rozpis služeb – úpravy celé tabulky: lidé, písně, texty, dny i střídání kapel. Po částech se nedává.</summary>
    public const string ScheduleEdit = "schedule.edit";

    /// <summary>Nastavení rozpisu – sloupce, import ze sheetu.</summary>
    public const string ScheduleSetup = "schedule.setup";

    /// <summary>Celé Staršovstvo: agenda, lidé, úkoly a zápisy (čtení i psaní). Jen starší a vikář.</summary>
    public const string EldersNotes = "elders.notes";

    /// <summary>Nastavení kostela – název, pozvánkový odkaz.</summary>
    public const string ChurchManage = "church.manage";

    /// <summary>Písně – seznam, co se kdy zpívalo, statistiky (jen čtení).</summary>
    public const string SongsRead = "songs.read";

    /// <summary>Písně – přidávání písní a zapisování, co se v neděli zpívalo, import.</summary>
    public const string SongsEdit = "songs.edit";

    /// <summary>Štítek „Nezpíváme“ (vidět i měnit) a přepínače na nezpívané a vyřazené písně.</summary>
    public const string SongsHidden = "songs.hidden";

    /// <summary>Kapely a jejich vedoucí (čtení).</summary>
    public const string BandsRead = "bands.read";

    /// <summary>Zakládání kapel, členové a vedoucí.</summary>
    public const string BandsManage = "bands.manage";

    /// <summary>„Role a štítky“ – kdo patří ke starším, hudebníkům, vedoucím a do služeb (jen jména).</summary>
    public const string TeamsRead = "teams.read";

    public static IReadOnlyList<string> All { get; } =
    [
        ScheduleRead, ScheduleEdit, ScheduleSetup,
        SongsRead, SongsHidden, SongsEdit,
        BandsRead, BandsManage,
        PeopleDirectory, PeopleDetails, NotesReadAll, CareManage,
        GroupsRead, GroupsLead, GroupsManage,
        EldersNotes,
        TeamsRead, PeopleManage, ChurchManage, PeopleImport, ServiceTypesManage, AccessManage, AuditRead,
    ];

    public static string Describe(string permission) => permission switch
    {
        ScheduleRead => L.T("Vidí rozpis a svoje služby", "See the rota and own duties"),
        ScheduleEdit => L.T("Upravuje celý rozpis (lidi, písně, kapely)", "Edit the whole rota (people, songs, bands)"),
        ScheduleSetup => L.T("Nastavuje sloupce a import rozpisu", "Set up rota columns and import"),
        PeopleDirectory => L.T("Vidí seznam lidí", "See the people list"),
        PeopleDetails => L.T("Vidí kontakty a detail lidí", "See contacts and details"),
        PeopleManage => L.T("Upravuje lidi, služby a vedoucí", "Edit people, services and leaders"),
        PeopleImport => L.T("Importuje lidi z CSV", "Import people from CSV"),
        GroupsRead => L.T("Vidí skupinky, kdo v nich je a kdo je vedoucí", "See groups, their members and leaders"),
        GroupsManage => L.T("Spravuje všechny skupinky", "Manage all groups"),
        GroupsLead => L.T("Zapisuje docházku skupinky, kterou vede", "Record attendance of the group they lead"),
        NotesReadAll => L.T("Vidí poznámky ke všem lidem", "See notes on everyone"),
        CareManage => L.T("Určuje, kdo se komu věnuje", "Assign who cares for whom"),
        ServiceTypesManage => L.T("Upravuje seznam služeb", "Edit the list of services"),
        AccessManage => L.T("Dává přístupy a role", "Grant access and roles"),
        ChurchManage => L.T("Mění nastavení kostela a pozvánkový odkaz", "Change church settings and invite link"),
        AuditRead => L.T("Vidí záznam změn (audit)", "See the audit log"),
        EldersNotes => L.T("Má přístup do Staršovstva (agenda, lidé, úkoly, zápisy)", "Has access to Elders (agenda, people, tasks, notes)"),
        SongsRead => L.T("Vidí písně a co se kdy hrálo", "See songs and when they were sung"),
        SongsHidden => L.T("Vidí a označuje písně, které nezpíváme, a může si ukázat vyřazené", "See and mark songs we do not sing, and show retired ones"),
        SongsEdit => L.T("Upravuje písně a co se hrálo", "Edit songs and what was sung"),
        BandsRead => L.T("Vidí kapely", "See bands"),
        BandsManage => L.T("Spravuje kapely", "Manage bands"),
        TeamsRead => L.T("Vidí role a štítky (kdo má kterou roli a službu)", "See roles and tags (who has which role and service)"),
        _ => permission,
    };
}
