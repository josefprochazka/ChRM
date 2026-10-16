using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;

namespace ChRM.Application.Groups;

/// <summary>
/// Kdo smí co se skupinkou. Nestačí role „Vedouci“ – musí být vedoucím právě této skupinky.
/// </summary>
public static class GroupAccess
{
    // Ukázka: autorizace nad konkrétním záznamem (resource-based) – rozhoduje vztah osoba ↔ skupinka, ne jen role.
    public static bool CanLead(ICurrentUser user, GroupAccessInfo group)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(group);

        return user.HasPermission(Permissions.GroupsManage)
            || (user.HasPermission(Permissions.GroupsLead) && group.LeaderPersonId == user.PersonId);
    }
}
