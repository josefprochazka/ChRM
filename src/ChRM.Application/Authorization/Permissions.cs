namespace ChRM.Application.Authorization;

/// <summary>
/// Oprávnění = co smí uživatel dělat. Endpointy kontrolují oprávnění, ne role –
/// nový modul jen přidá konstantu a mapování v <see cref="RolePermissions"/>.
/// </summary>
public static class Permissions
{
    /// <summary>Seznam lidí: jméno, příjmení, štítek, služby.</summary>
    public const string PeopleDirectory = "people.directory";

    /// <summary>Detail osoby, e-mail, pokročilé filtry, noví příchozí.</summary>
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

    /// <summary>Přístupy a role (včetně povýšení na admina).</summary>
    public const string AccessManage = "access.manage";

    /// <summary>Auditní záznam.</summary>
    public const string AuditRead = "audit.read";

    public static IReadOnlyDictionary<string, string> Descriptions { get; } = new Dictionary<string, string>
    {
        [PeopleDirectory] = "Seznam lidí (jméno, štítek, služby)",
        [PeopleDetails] = "Detail osoby, e-mail, filtry, noví příchozí",
        [PeopleManage] = "Správa lidí a jejich služeb",
        [PeopleImport] = "Import lidí z CSV",
        [GroupsManage] = "Správa všech skupinek a docházky",
        [GroupsLead] = "Vedení vlastní skupinky (členové, docházka)",
        [NotesReadAll] = "Poznámky ke všem lidem",
        [CareManage] = "Přiřazení, kdo se komu věnuje",
        [ServiceTypesManage] = "Číselník služeb",
        [AccessManage] = "Přístupy a role",
        [AuditRead] = "Auditní záznam",
    };
}
