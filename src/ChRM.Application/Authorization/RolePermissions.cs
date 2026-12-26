using System.Collections.Frozen;
using ChRM.Domain.Access;
using ChRM.Domain.Organizations;

namespace ChRM.Application.Authorization;

/// <summary>
/// Jediné místo, kde se role mapují na oprávnění. Tady jsou výchozí práva; kostel si je může u každé role
/// (kromě správce) změnit. Používá ho přihlášení, /api/me (React podle toho skrývá UI) i obrazovka „Co kdo smí“.
/// </summary>
public static class RolePermissions
{
    // Ukázka: výchozí stav „vše zakázáno“ – role dostane jen výslovně vyjmenovaná oprávnění.
    private static readonly FrozenDictionary<string, FrozenSet<string>> Map = new Dictionary<string, FrozenSet<string>>
    {
        [Roles.Member] = FrozenSet.Create(Permissions.PeopleDirectory, Permissions.ScheduleRead, Permissions.SongsRead),

        // Kdo slouží (hudebník, vítač…), vidí rozpis a své služby, i když jinou roli nemá.
        [Roles.Serving] = FrozenSet.Create(Permissions.ScheduleRead),

        // Hudebník čte i opravuje písně (texty, akordy), vidí kapely (kdo je vede) a rozpis.
        [Roles.Musician] = FrozenSet.Create(Permissions.SongsRead, Permissions.SongsEdit, Permissions.BandsRead, Permissions.ScheduleRead),

        // Vedoucí kapely (odvozeno z kapel) má totéž, i když roli Hudebník nemá.
        [Roles.BandLeader] = FrozenSet.Create(Permissions.SongsRead, Permissions.SongsEdit, Permissions.BandsRead, Permissions.ScheduleRead),
        [Roles.Elder] = FrozenSet.Create(Permissions.PeopleDirectory, Permissions.ScheduleRead, Permissions.SongsRead, Permissions.EldersNotes),
        [Roles.Leader] = FrozenSet.Create(
            Permissions.PeopleDirectory,
            Permissions.PeopleDetails,
            Permissions.GroupsLead,
            Permissions.NotesReadAll,
            Permissions.CareManage,
            Permissions.ScheduleRead,
            Permissions.ScheduleEdit,
            Permissions.SongsRead),
        [Roles.Admin] = FrozenSet.Create([.. Permissions.All]),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static IReadOnlySet<string> ForRole(string role) =>
        Map.TryGetValue(role, out var permissions) ? permissions : FrozenSet<string>.Empty;

    /// <summary>Práva role v kostele: vlastní nastavení, jinak výchozí. Správce smí vždy všechno.</summary>
    public static IReadOnlySet<string> ForRole(string role, IReadOnlyDictionary<string, List<string>>? custom) =>
        custom is not null && Roles.Configurable.Contains(role, StringComparer.Ordinal) && custom.TryGetValue(role, out var permissions)
            ? permissions.Where(PermissionRules.CanGrant).ToHashSet(StringComparer.Ordinal)
            : ForRole(role);

    /// <summary>Oprávnění po zohlednění vlastních práv rolí a zapnutých modulů kostela – počítá se při každém požadavku.</summary>
    public static IReadOnlySet<string> Effective(
        IEnumerable<string> roles, IEnumerable<string> modules, IReadOnlyDictionary<string, List<string>>? custom = null)
    {
        var roleList = roles.ToList();
        var isAdmin = roleList.Contains(Roles.Admin, StringComparer.Ordinal);
        var enabled = modules.ToHashSet(StringComparer.Ordinal);
        return roleList.SelectMany(role => ForRole(role, custom))
            .Where(permission => ModulePermissions.IsAvailable(permission, enabled, isAdmin))
            .ToHashSet(StringComparer.Ordinal);
    }
}

/// <summary>Pravidla pro nastavování práv rolím.</summary>
public static class PermissionRules
{
    /// <summary>
    /// Jen pro správce: kdo spravuje přístupy, mohl by si roli správce přidělit sám, a obrazovky ostatních
    /// jsou součástí správy přístupů.
    /// </summary>
    private static readonly FrozenSet<string> AdminOnly = FrozenSet.Create(
        Permissions.AccessManage, Permissions.PeopleImport, Permissions.ServiceTypesManage, Permissions.AuditRead, Permissions.GroupsManage);

    /// <summary>Co musí mít člověk navíc, aby mu oprávnění k něčemu bylo (upravovat písně nejde bez jejich čtení).</summary>
    private static readonly FrozenDictionary<string, string[]> Required = new Dictionary<string, string[]>
    {
        [Permissions.ScheduleEdit] = [Permissions.ScheduleRead],
        [Permissions.ScheduleSetup] = [Permissions.ScheduleRead, Permissions.ScheduleEdit],
        [Permissions.SongsEdit] = [Permissions.SongsRead],
        [Permissions.BandsManage] = [Permissions.BandsRead, Permissions.PeopleDirectory],
        [Permissions.PeopleDetails] = [Permissions.PeopleDirectory],
        [Permissions.PeopleManage] = [Permissions.PeopleDirectory, Permissions.PeopleDetails],
        [Permissions.NotesReadAll] = [Permissions.PeopleDirectory, Permissions.PeopleDetails],
        [Permissions.CareManage] = [Permissions.PeopleDirectory, Permissions.PeopleDetails],
        [Permissions.GroupsLead] = [Permissions.PeopleDirectory],
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static bool CanGrant(string permission) =>
        !AdminOnly.Contains(permission) && Permissions.All.Contains(permission, StringComparer.Ordinal);

    public static IReadOnlyList<string> RequiredFor(string permission) => Required.GetValueOrDefault(permission) ?? [];

    /// <summary>Doplní, co je k vybraným oprávněním potřeba; pevné pořadí, bez duplicit.</summary>
    public static IReadOnlyList<string> Complete(IEnumerable<string> permissions)
    {
        var set = permissions.SelectMany(p => RequiredFor(p).Append(p)).ToHashSet(StringComparer.Ordinal);
        return [.. Permissions.All.Where(set.Contains)];
    }
}

/// <summary>Které oprávnění patří kterému modulu. Oprávnění mimo moduly (správa přístupů, nastavení) platí vždy.</summary>
public static class ModulePermissions
{
    private static readonly FrozenDictionary<string, string> ModuleOf = new Dictionary<string, string>
    {
        [Permissions.ScheduleRead] = ChurchModules.Schedule,
        [Permissions.ScheduleEdit] = ChurchModules.Schedule,
        [Permissions.ScheduleSetup] = ChurchModules.Schedule,
        [Permissions.SongsRead] = ChurchModules.Songs,
        [Permissions.SongsEdit] = ChurchModules.Songs,
        [Permissions.BandsRead] = ChurchModules.Bands,
        [Permissions.BandsManage] = ChurchModules.Bands,
        [Permissions.PeopleDirectory] = ChurchModules.People,
        [Permissions.PeopleDetails] = ChurchModules.People,
        [Permissions.NotesReadAll] = ChurchModules.People,
        [Permissions.CareManage] = ChurchModules.People,
        [Permissions.GroupsManage] = ChurchModules.Groups,
        [Permissions.GroupsLead] = ChurchModules.Groups,
        [Permissions.EldersNotes] = ChurchModules.Elders,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Admin vidí seznam lidí vždy – potřebuje ho na správu přístupů a rolí (matrika).</summary>
    private static readonly FrozenSet<string> AdminAlways = FrozenSet.Create(Permissions.PeopleDirectory, Permissions.PeopleDetails);

    public static string? ModuleFor(string permission) => ModuleOf.GetValueOrDefault(permission);

    public static bool IsAvailable(string permission, IReadOnlySet<string> enabledModules, bool isAdmin) =>
        (isAdmin && AdminAlways.Contains(permission))
        || ModuleFor(permission) is not { } module
        || enabledModules.Contains(module);
}
