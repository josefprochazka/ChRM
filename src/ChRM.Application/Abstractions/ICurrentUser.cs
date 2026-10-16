using ChRM.Application.Authorization;
using ChRM.Application.Common;
using RoleNames = ChRM.Domain.Access.Roles;

namespace ChRM.Application.Abstractions;

/// <summary>Přihlášený uživatel – osoba, organizace a role (z claimů cookie).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid PersonId { get; }

    Guid OrganizationId { get; }

    IReadOnlyCollection<string> Roles { get; }
}

public static class CurrentUserExtensions
{
    public static bool IsAdmin(this ICurrentUser user) => user.Roles.Contains(RoleNames.Admin);

    public static bool HasPermission(this ICurrentUser user, string permission) =>
        RolePermissions.HasPermission(user.Roles, permission);

    public static void EnsurePermission(this ICurrentUser user, string permission)
    {
        if (!user.HasPermission(permission))
        {
            throw new ForbiddenAccessException();
        }
    }
}
