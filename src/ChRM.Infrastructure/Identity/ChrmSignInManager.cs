using System.Security.Claims;
using ChRM.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ChRM.Infrastructure.Identity;

/// <summary>
/// Identity sign-in rozšířený o seznam povolených: přihlásit se smí jen účet, jehož osoba
/// má přístup a není odebraná. Kontroluje se při přihlášení i při každém dalším požadavku.
/// </summary>
// Ukázka: rozšíření ASP.NET Core Identity – totožnost (Google/heslo) je oddělená od oprávnění (allowlist).
public sealed class ChrmSignInManager(
    UserManager<AppUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<AppUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<AppUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<AppUser> confirmation,
    ChrmDbContext db)
    : SignInManager<AppUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    public override async Task<bool> CanSignInAsync(AppUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return await base.CanSignInAsync(user) && await IsOnAllowlistAsync(user);
    }

    /// <summary>
    /// Volá se při každém požadavku (ValidationInterval = 0): změněný security stamp nebo
    /// odebraný přístup = okamžité odhlášení.
    /// </summary>
    public override async Task<AppUser?> ValidateSecurityStampAsync(ClaimsPrincipal? principal)
    {
        var user = await base.ValidateSecurityStampAsync(principal);
        return user is not null && await IsOnAllowlistAsync(user) ? user : null;
    }

    /// <summary>Je osoba účtu na seznamu povolených? (Bez požadavku na potvrzený e-mail – pro pozvánku a reset hesla.)</summary>
    public Task<bool> IsOnAllowlistAsync(AppUser user) =>
        // Při přihlašování ještě není známá organizace → filtr vypneme a organizaci porovnáme ručně.
        db.People
            .IgnoreQueryFilters([ChrmDbContext.TenantFilter])
            .AnyAsync(p => p.Id == user.PersonId
                           && p.OrganizationId == user.OrganizationId
                           && p.HasAccess
                           && p.ArchivedAt == null);
}
