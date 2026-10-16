using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace ChRM.Infrastructure.Identity;

/// <summary>Do přihlašovací cookie přidá Id osoby a organizace (role přidává Identity sama).</summary>
public sealed class ChrmClaimsPrincipalFactory(
    UserManager<AppUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<AppUser, IdentityRole<Guid>>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(ChrmClaimTypes.PersonId, user.PersonId.ToString("D", CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim(ChrmClaimTypes.OrganizationId, user.OrganizationId.ToString("D", CultureInfo.InvariantCulture)));
        return identity;
    }
}
