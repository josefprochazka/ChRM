using System.Globalization;
using System.Security.Claims;
using ChRM.Application.Authorization;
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
            identity.AddClaim(new Claim(ChrmClaimTypes.PersonId, membership.PersonId.ToString("D", CultureInfo.InvariantCulture)));
            identity.AddClaim(new Claim(ChrmClaimTypes.OrganizationId, membership.OrganizationId.ToString("D", CultureInfo.InvariantCulture)));
            List<string> roles = [.. membership.Roles];
            if (membership.HasServices)
            {
                roles.Add(Domain.Access.Roles.Serving);
            }

            if (membership.LeadsBand)
            {
                roles.Add(Domain.Access.Roles.BandLeader);
            }

            foreach (var role in roles)
            {
                identity.AddClaim(new Claim(ChrmClaimTypes.ChurchRole, role));
            }

            foreach (var permission in RolePermissions.Effective(roles, membership.Modules, membership.CustomRolePermissions))
            {
                identity.AddClaim(new Claim(ChrmClaimTypes.ChurchPermission, permission));
            }

            foreach (var module in membership.Modules)
            {
                identity.AddClaim(new Claim(ChrmClaimTypes.ChurchModule, module));
            }
        }

        return identity;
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
            .Join(db.Organizations.Where(o => o.BlockedAt == null), p => p.OrganizationId, o => o.Id, (p, o) => new { p.Id, p.OrganizationId, p.Roles, o.Name, o.Modules, o.CustomRolePermissions })
            .OrderBy(m => m.Name)
            .ToListAsync();

        var chosen = memberships.FirstOrDefault(m => m.OrganizationId == user.CurrentOrganizationId) ?? memberships.FirstOrDefault();
        if (chosen is null)
        {
            return null;
        }

        var hasServices = await db.PersonServices
            .IgnoreQueryFilters([ChrmDbContext.TenantFilter])
            .AnyAsync(s => s.PersonId == chosen.Id && s.OrganizationId == chosen.OrganizationId && s.ServiceType.IsActive);
        var leadsBand = await db.BandMembers
            .IgnoreQueryFilters([ChrmDbContext.TenantFilter])
            .AnyAsync(m => m.PersonId == chosen.Id && m.OrganizationId == chosen.OrganizationId && m.IsLeader);
        return new ChurchMembership(chosen.Id, chosen.OrganizationId, chosen.Roles, hasServices, leadsBand, chosen.Modules, chosen.CustomRolePermissions);
    }

    internal sealed record ChurchMembership(
        Guid PersonId, Guid OrganizationId, IReadOnlyList<string> Roles, bool HasServices, bool LeadsBand, IReadOnlyList<string> Modules,
        IReadOnlyDictionary<string, List<string>>? CustomRolePermissions);
}
