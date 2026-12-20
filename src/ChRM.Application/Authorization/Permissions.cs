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

    /// <summary>Zakládání a úpravy všech skupinek, docházka všude.</summary>
    public const string GroupsManage = "groups.manage";

    /// <summary>Vedení skupinky – členové a docházka, ale jen u skupinek, které člověk vede.</summary>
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

    /// <summary>Rozpis služeb – zapisování lidí a textů do buněk, poznámky ke dnům.</summary>
    public const string ScheduleEdit = "schedule.edit";

    /// <summary>Nastavení rozpisu – sloupce, import ze sheetu.</summary>
    public const string ScheduleSetup = "schedule.setup";

    /// <summary>Zápisky ze staršovstva (čtení i psaní).</summary>
    public const string EldersNotes = "elders.notes";

    /// <summary>Nastavení kostela – název, pozvánkový odkaz, moduly.</summary>
    public const string ChurchManage = "church.manage";

    /// <summary>Písně – seznam, co se kdy zpívalo, statistiky (jen čtení).</summary>
    public const string SongsRead = "songs.read";

    /// <summary>Písně – přidávání písní a zapisování, co se v neděli zpívalo, import.</summary>
    public const string SongsEdit = "songs.edit";

    /// <summary>Kapely a jejich vedoucí (čtení).</summary>
    public const string BandsRead = "bands.read";

    /// <summary>Zakládání kapel, členové a vedoucí.</summary>
    public const string BandsManage = "bands.manage";

    public static IReadOnlyList<string> All { get; } =
    [
        ScheduleRead, ScheduleEdit, ScheduleSetup, PeopleDirectory, PeopleDetails, PeopleManage, PeopleImport,
        GroupsManage, GroupsLead, NotesReadAll, CareManage, ServiceTypesManage, AccessManage, ChurchManage, AuditRead,
        EldersNotes, SongsRead, SongsEdit, BandsRead, BandsManage,
    ];

    public static string Describe(string permission) => permission switch
    {
        ScheduleRead => L.T("Rozpis služeb (čtení, moje služby)", "Duty rota (read, my duties)"),
        ScheduleEdit => L.T("Plánování rozpisu služeb", "Planning the duty rota"),
        ScheduleSetup => L.T("Nastavení rozpisu (sloupce, import)", "Rota setup (columns, import)"),
        PeopleDirectory => L.T("Seznam lidí (jméno, štítek, služby)", "People directory (name, label, services)"),
        PeopleDetails => L.T("Detail osoby, kontakt, filtry, noví příchozí", "Person detail, contact, filters, newcomers"),
        PeopleManage => L.T("Správa lidí a jejich služeb", "Managing people and their services"),
        PeopleImport => L.T("Import lidí z CSV", "Importing people from CSV"),
        GroupsManage => L.T("Správa všech skupinek a docházky", "Managing all groups and attendance"),
        GroupsLead => L.T("Vedení vlastní skupinky (členové, docházka)", "Leading own group (members, attendance)"),
        NotesReadAll => L.T("Poznámky ke všem lidem", "Notes on everyone"),
        CareManage => L.T("Přiřazení, kdo se komu věnuje", "Assigning who cares for whom"),
        ServiceTypesManage => L.T("Číselník služeb", "Service types"),
        AccessManage => L.T("Přístupy, role, pozvánky a žádosti o vstup", "Access, roles, invitations and join requests"),
        ChurchManage => L.T("Nastavení kostela a pozvánkový odkaz", "Church settings and invite link"),
        AuditRead => L.T("Auditní záznam", "Audit log"),
        EldersNotes => L.T("Zápisky ze staršovstva", "Elders' meeting notes"),
        SongsRead => L.T("Písně (čtení, statistiky)", "Songs (read, statistics)"),
        SongsEdit => L.T("Zapisování písní a co se zpívalo", "Editing songs and what was sung"),
        BandsRead => L.T("Kapely a jejich vedoucí", "Bands and their leaders"),
        BandsManage => L.T("Správa kapel", "Managing bands"),
        _ => permission,
    };
}
