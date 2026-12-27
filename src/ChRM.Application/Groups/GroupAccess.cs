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

    /// <summary>
    /// Přidávat a odebírat členy smí správce skupinek a každý, kdo nějakou skupinku vede – i v ostatních skupinkách.
    /// Plyne to přímo z vedení skupinky, žádné právo k tomu role mít nemusí.
    /// </summary>
    public static bool CanEditMembers(ICurrentUser user, IReadOnlyCollection<Guid> ledGroupIds)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(ledGroupIds);

        return user.HasPermission(Permissions.GroupsManage) || ledGroupIds.Count > 0;
    }
}
