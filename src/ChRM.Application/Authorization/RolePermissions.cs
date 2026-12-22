using System.Collections.Frozen;
using ChRM.Domain.Access;
using ChRM.Domain.Organizations;

namespace ChRM.Application.Authorization;

/// <summary>
/// Jediné místo, kde se role mapují na oprávnění. Používá ho serverová autorizace,
/// endpoint /api/me (React podle toho skrývá UI) i admin přehled „co kdo vidí“.
/// </summary>
public static class RolePermissions
{
    // Ukázka: výchozí stav „vše zakázáno“ – role dostane jen výslovně vyjmenovaná oprávnění.
    private static readonly FrozenDictionary<string, FrozenSet<string>> Map = new Dictionary<string, FrozenSet<string>>
    {
        [Roles.Member] = FrozenSet.Create(Permissions.PeopleDirectory, Permissions.ScheduleRead),

        // Kdo slouží (hudebník, vítač…), vidí rozpis a své služby, i když jinou roli nemá.
        [Roles.Serving] = FrozenSet.Create(Permissions.ScheduleRead),

        // Hudebník čte i opravuje písně (texty, akordy), vidí kapely (kdo je vede) a rozpis.
        [Roles.Musician] = FrozenSet.Create(Permissions.SongsRead, Permissions.SongsEdit, Permissions.BandsRead, Permissions.ScheduleRead),

        // Vedoucí kapely (odvozeno z kapel) má totéž, i když roli Hudebník nemá.
        [Roles.BandLeader] = FrozenSet.Create(Permissions.SongsRead, Permissions.SongsEdit, Permissions.BandsRead, Permissions.ScheduleRead),
        [Roles.Elder] = FrozenSet.Create(Permissions.PeopleDirectory, Permissions.ScheduleRead, Permissions.EldersNotes),
        [Roles.Leader] = FrozenSet.Create(
            Permissions.PeopleDirectory,
            Permissions.PeopleDetails,
            Permissions.GroupsLead,
            Permissions.NotesReadAll,
            Permissions.CareManage,
            Permissions.ScheduleRead,
            Permissions.ScheduleEdit),
        [Roles.Admin] = FrozenSet.Create([.. Permissions.All]),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static IReadOnlySet<string> ForRole(string role) =>
        Map.TryGetValue(role, out var permissions) ? permissions : FrozenSet<string>.Empty;

    public static IReadOnlySet<string> ForRoles(IEnumerable<string> roles) =>
        roles.SelectMany(ForRole).ToHashSet(StringComparer.Ordinal);

    public static bool HasPermission(IEnumerable<string> roles, string permission) =>
        roles.Any(role => ForRole(role).Contains(permission));

    /// <summary>Oprávnění po zohlednění zapnutých modulů kostela – tohle se kontroluje u každého požadavku.</summary>
    public static IReadOnlySet<string> Effective(IEnumerable<string> roles, IEnumerable<string> modules)
    {
        var roleList = roles.ToList();
        var isAdmin = roleList.Contains(Roles.Admin, StringComparer.Ordinal);
        var enabled = modules.ToHashSet(StringComparer.Ordinal);
        return ForRoles(roleList)
            .Where(permission => ModulePermissions.IsAvailable(permission, enabled, isAdmin))
            .ToHashSet(StringComparer.Ordinal);
    }

    public static bool HasEffectivePermission(IEnumerable<string> roles, IEnumerable<string> modules, string permission)
    {
        var roleList = roles.ToList();
        return HasPermission(roleList, permission)
            && ModulePermissions.IsAvailable(permission, modules.ToHashSet(StringComparer.Ordinal), roleList.Contains(Roles.Admin, StringComparer.Ordinal));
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
