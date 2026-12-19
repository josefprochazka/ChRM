using System.Collections.Frozen;
using ChRM.Domain.Access;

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
}
