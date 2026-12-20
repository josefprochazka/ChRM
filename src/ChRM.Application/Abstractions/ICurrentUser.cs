using ChRM.Application.Authorization;
using ChRM.Application.Common;
using RoleNames = ChRM.Domain.Access.Roles;

namespace ChRM.Application.Abstractions;

/// <summary>
/// Přihlášený uživatel (z claimů cookie). Účet je jeden pro celou platformu; osoba, kostel a role
/// platí pro kostel, který má uživatel právě otevřený.
/// </summary>
public interface ICurrentUser
{
    /// <summary>Přihlášený a má otevřený kostel (osoba + organizace). Většina endpointů to vyžaduje.</summary>
    bool IsAuthenticated { get; }

    /// <summary>Přihlášený účet – i bez kostela (osobní část, založení kostela, žádost o vstup).</summary>
    bool IsSignedIn { get; }

    Guid UserId { get; }

    Guid PersonId { get; }

    Guid OrganizationId { get; }

    /// <summary>Role v aktuálním kostele.</summary>
    IReadOnlyCollection<string> Roles { get; }

    /// <summary>Zapnuté moduly aktuálního kostela – vypnutý modul = jeho oprávnění nemá nikdo.</summary>
    IReadOnlyCollection<string> Modules { get; }

    bool IsPlatformAdmin { get; }
}

public static class CurrentUserExtensions
{
    public static bool IsAdmin(this ICurrentUser user) => user.Roles.Contains(RoleNames.Admin);

    public static bool HasPermission(this ICurrentUser user, string permission) =>
        RolePermissions.HasEffectivePermission(user.Roles, user.Modules, permission);

    public static IReadOnlySet<string> EffectivePermissions(this ICurrentUser user) =>
        RolePermissions.Effective(user.Roles, user.Modules);

    public static void EnsurePermission(this ICurrentUser user, string permission)
    {
        if (!user.HasPermission(permission))
        {
            throw new ForbiddenAccessException();
        }
    }
}
