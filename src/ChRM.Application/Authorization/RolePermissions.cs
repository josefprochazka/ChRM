using System.Collections.Frozen;
using ChRM.Domain.Access;

namespace ChRM.Application.Authorization;

/// <summary>
/// Jediné místo, kde se role mapují na oprávnění. Tady jsou výchozí práva; kostel si je může u každé role
/// (kromě správce) změnit. Používá ho přihlášení, /api/me (React podle toho skrývá UI) i obrazovka „Co kdo smí“.
/// </summary>
public static class RolePermissions
{
    // „Role a štítky“ (TeamsRead) vidí Služebník, Starší, Vikář a správce (Josef 2027-01-02).
    // Ukázka: výchozí stav „vše zakázáno“ – role dostane jen výslovně vyjmenovaná oprávnění.
    private static readonly FrozenDictionary<string, FrozenSet<string>> Map = new Dictionary<string, FrozenSet<string>>
    {
        [Roles.Member] = FrozenSet.Create(Permissions.PeopleDirectory, Permissions.ScheduleRead, Permissions.SongsRead, Permissions.GroupsRead),

        // Hudebník čte i opravuje písně (texty, akordy), vidí kapely (kdo je vede) a upravuje celý rozpis.
        [Roles.Musician] = FrozenSet.Create(Permissions.SongsRead, Permissions.SongsHidden, Permissions.SongsEdit, Permissions.BandsRead, Permissions.ScheduleRead, Permissions.ScheduleEdit),

        // Vedoucí kapely je i Hudebník a navíc zakládá a upravuje kapely (k tomu potřebuje vybírat ze seznamu lidí).
        [Roles.BandLeader] = FrozenSet.Create(
            Permissions.SongsRead, Permissions.SongsHidden, Permissions.SongsEdit, Permissions.BandsRead, Permissions.BandsManage, Permissions.PeopleDirectory, Permissions.ScheduleRead, Permissions.ScheduleEdit),

        // Služebník vidí rozpis a své služby, i když jinou roli nemá.
        [Roles.Serving] = FrozenSet.Create(Permissions.ScheduleRead, Permissions.TeamsRead),
        [Roles.Elder] = FrozenSet.Create(Permissions.PeopleDirectory, Permissions.ScheduleRead, Permissions.SongsRead, Permissions.SongsHidden, Permissions.EldersNotes, Permissions.GroupsRead, Permissions.TeamsRead),

        // Vikář má zatím totéž co starší; až se to změní, stačí upravit tady (nebo v „Co kdo smí“).
        [Roles.Vicar] = FrozenSet.Create(Permissions.PeopleDirectory, Permissions.ScheduleRead, Permissions.SongsRead, Permissions.SongsHidden, Permissions.EldersNotes, Permissions.GroupsRead, Permissions.TeamsRead),
        [Roles.Admin] = FrozenSet.Create([.. Permissions.All]),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static IReadOnlySet<string> ForRole(string role) =>
        Map.TryGetValue(role, out var permissions) ? permissions : FrozenSet<string>.Empty;

    /// <summary>Práva role v kostele: vlastní nastavení, jinak výchozí. Správce smí vždy všechno.</summary>
    public static IReadOnlySet<string> ForRole(string role, IReadOnlyDictionary<string, List<string>>? custom) =>
        custom is not null && role != Roles.Admin && custom.TryGetValue(role, out var permissions)
            ? PermissionRules.Complete(permissions.Where(p => PermissionRules.CanGrantTo(role, p))).ToHashSet(StringComparer.Ordinal)
            : ForRole(role);

    /// <summary>Oprávnění po zohlednění vlastních práv rolí – počítá se při každém požadavku.</summary>
    public static IReadOnlySet<string> Effective(IEnumerable<string> roles, IReadOnlyDictionary<string, List<string>>? custom = null) =>
        roles.SelectMany(role => ForRole(role, custom)).ToHashSet(StringComparer.Ordinal);
}

/// <summary>Pravidla pro nastavování práv rolím.</summary>
public static class PermissionRules
{
    /// <summary>Co musí mít člověk navíc, aby mu oprávnění k něčemu bylo (upravovat písně nejde bez jejich čtení).</summary>
    private static readonly FrozenDictionary<string, string[]> Required = new Dictionary<string, string[]>
    {
        [Permissions.ScheduleEdit] = [Permissions.ScheduleRead, Permissions.BandsRead],
        [Permissions.ScheduleSetup] = [Permissions.ScheduleRead, Permissions.ScheduleEdit, Permissions.BandsRead],
        [Permissions.SongsEdit] = [Permissions.SongsRead],
        [Permissions.SongsHidden] = [Permissions.SongsRead],
        [Permissions.BandsManage] = [Permissions.BandsRead, Permissions.PeopleDirectory],
        [Permissions.PeopleDetails] = [Permissions.PeopleDirectory],
        [Permissions.PeopleManage] = [Permissions.PeopleDirectory, Permissions.PeopleDetails],
        [Permissions.NotesReadAll] = [Permissions.PeopleDirectory, Permissions.PeopleDetails],
        [Permissions.CareManage] = [Permissions.PeopleDirectory, Permissions.PeopleDetails],
        [Permissions.GroupsManage] = [Permissions.GroupsRead, Permissions.PeopleDirectory, Permissions.PeopleDetails],
        [Permissions.ServiceTypesManage] = [Permissions.PeopleDirectory],
        [Permissions.GroupsLead] = [Permissions.PeopleDirectory, Permissions.GroupsRead],
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// Správce smí roli povolit cokoli kromě správy přístupů – kdo ji má, mohl by si roli správce přidělit sám.
    /// Na obrazovce „Co kdo smí“ se proto ani nenabízí.
    /// </summary>
    public static bool CanGrant(string permission) =>
        permission != Permissions.AccessManage && Permissions.All.Contains(permission, StringComparer.Ordinal);

    /// <summary>Staršovstvo nejde povolit nikomu jinému než starším a vikářům (správce ho má vždy).</summary>
    public static bool CanGrantTo(string role, string permission) =>
        CanGrant(permission) && (OnlyFor(permission) is not { } roles || roles.Contains(role, StringComparer.Ordinal));

    /// <summary>Role, kterým jediným jde oprávnění dát; null = kterékoli.</summary>
    public static IReadOnlyList<string>? OnlyFor(string permission) =>
        permission == Permissions.EldersNotes ? [Roles.Elder, Roles.Vicar] : null;

    public static IReadOnlyList<string> RequiredFor(string permission) => Required.GetValueOrDefault(permission) ?? [];

    /// <summary>Doplní, co je k vybraným oprávněním potřeba; pevné pořadí, bez duplicit.</summary>
    public static IReadOnlyList<string> Complete(IEnumerable<string> permissions)
    {
        var set = permissions.SelectMany(p => RequiredFor(p).Append(p)).ToHashSet(StringComparer.Ordinal);
        return [.. Permissions.All.Where(set.Contains)];
    }
}

/// <summary>Do které části aplikace oprávnění patří – jen pro nadpisy na obrazovce „Co kdo smí“.</summary>
public static class PermissionAreas
{
    public static string? For(string permission) => permission switch
    {
        Permissions.ScheduleRead or Permissions.ScheduleEdit or Permissions.ScheduleSetup => "schedule",
        Permissions.SongsRead or Permissions.SongsHidden or Permissions.SongsEdit => "songs",
        Permissions.BandsRead or Permissions.BandsManage => "bands",
        Permissions.PeopleDirectory or Permissions.PeopleDetails or Permissions.NotesReadAll or Permissions.CareManage => "people",
        Permissions.GroupsRead or Permissions.GroupsLead or Permissions.GroupsManage => "groups",
        Permissions.EldersNotes => "elders",
        _ => null,
    };
}
