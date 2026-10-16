using Microsoft.AspNetCore.Identity;

namespace ChRM.Infrastructure.Identity;

/// <summary>
/// Přihlašovací účet (ASP.NET Core Identity) – jen totožnost. Oprávnění určuje propojená
/// osoba (<see cref="PersonId"/>, seznam povolených) a role.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public Guid PersonId { get; set; }

    public Guid OrganizationId { get; set; }
}

public static class ChrmClaimTypes
{
    public const string PersonId = "person_id";
    public const string OrganizationId = "org_id";
    public const string EmailVerified = "email_verified";
}
