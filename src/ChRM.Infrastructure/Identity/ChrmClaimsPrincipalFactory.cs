using System.Globalization;
using System.Security.Claims;
using ChRM.Application.Authorization;
using ChRM.Domain.Services;
using ChRM.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ChRM.Infrastructure.Identity;

/// <summary>
/// Do přihlašovací cookie přidá otevřený kostel: Id osoby, kostela a role v něm. Volá se při každém požadavku
/// (SecurityStampValidator s intervalem 0), takže přepnutí kostela, nová role i odebraný přístup platí hned.
/// </summary>
// Ukázka: jedna identita (účet) + kontext tenanta v claimech – oprávnění se počítají čerstvě z databáze.
public sealed class ChrmClaimsPrincipalFactory(
    UserManager<AppUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<IdentityOptions> options,
    ChrmDbContext db)
    : UserClaimsPrincipalFactory<AppUser, IdentityRole<Guid>>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var identity = await base.GenerateClaimsAsync(user);

        var membership = await FindMembershipAsync(db, user);
        if (membership is not null)
        {
            AddChurchClaims(identity, membership);
        }

        return identity;
    }

    internal static void AddChurchClaims(ClaimsIdentity identity, ChurchMembership membership)
    {
        identity.AddClaim(new Claim(ChrmClaimTypes.PersonId, membership.PersonId.ToString("D", CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim(ChrmClaimTypes.OrganizationId, membership.OrganizationId.ToString("D", CultureInfo.InvariantCulture)));
        var roles = Domain.Access.Roles.Of(membership.Roles, membership.Services);
        foreach (var role in roles)
        {
            identity.AddClaim(new Claim(ChrmClaimTypes.ChurchRole, role));
        }

        foreach (var permission in RolePermissions.Effective(roles, membership.CustomRolePermissions))
        {
            identity.AddClaim(new Claim(ChrmClaimTypes.ChurchPermission, permission));
        }
    }

    /// <summary>
    /// Kostel, který se uživateli otevře: naposledy použitý, jinak první, kde má přístup.
    /// Zablokovaný kostel nebo odebraný přístup = jako by ho neměl.
    /// </summary>
    internal static async Task<ChurchMembership?> FindMembershipAsync(ChrmDbContext db, AppUser user)
    {
        var memberships = await db.People
            .IgnoreQueryFilters([ChrmDbContext.TenantFilter])
            .Where(p => p.UserId == user.Id && p.HasAccess && p.ArchivedAt == null)
            .Join(db.Organizations.Where(o => o.BlockedAt == null), p => p.OrganizationId, o => o.Id, (p, o) => new { p.Id, p.OrganizationId, o.Name })
            .OrderBy(m => m.Name)
            .ToListAsync();

        var chosen = memberships.FirstOrDefault(m => m.OrganizationId == user.CurrentOrganizationId) ?? memberships.FirstOrDefault();
        return chosen is null ? null : await FindPersonAsync(db, chosen.Id, chosen.OrganizationId, CancellationToken.None);
    }

    /// <summary>Člověk s přístupem v daném kostele i s rolemi a službami; bez přístupu null.</summary>
    internal static async Task<ChurchMembership?> FindPersonAsync(ChrmDbContext db, Guid personId, Guid organizationId, CancellationToken cancellationToken)
    {
        var chosen = await db.People
            .IgnoreQueryFilters([ChrmDbContext.TenantFilter])
            .Where(p => p.Id == personId && p.OrganizationId == organizationId && p.HasAccess && p.ArchivedAt == null)
            .Join(db.Organizations.Where(o => o.BlockedAt == null), p => p.OrganizationId, o => o.Id, (p, o) => new { p.Id, p.OrganizationId, p.UserId, p.Roles, o.CustomRolePermissions })
            .FirstOrDefaultAsync(cancellationToken);
        if (chosen is null)
        {
            return null;
        }

        var services = await db.PersonServices
            .IgnoreQueryFilters([ChrmDbContext.TenantFilter])
            .Where(s => s.PersonId == chosen.Id && s.OrganizationId == chosen.OrganizationId && s.ServiceType.IsActive)
            .Select(s => new { s.ServiceType.Code, s.ServiceType.Kind })
            .ToListAsync(cancellationToken);
        return new ChurchMembership(
            chosen.Id, chosen.OrganizationId, chosen.UserId, chosen.Roles, [.. services.Select(s => (s.Code, s.Kind))], chosen.CustomRolePermissions);
    }

    internal sealed record ChurchMembership(
        Guid PersonId, Guid OrganizationId, Guid? UserId, IReadOnlyList<string> Roles, IReadOnlyList<(string Code, ServiceKind Kind)> Services,
        IReadOnlyDictionary<string, List<string>>? CustomRolePermissions);
}
