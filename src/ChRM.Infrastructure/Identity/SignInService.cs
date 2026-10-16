using System.Security.Claims;
using System.Text;
using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ChRM.Infrastructure.Identity;

public enum SignInOutcome
{
    Success,
    Failed,
    LockedOut,
}

public interface ISignInService
{
    Task<SignInOutcome> PasswordSignInAsync(string email, string password);

    AuthenticationProperties CreateExternalChallenge(string provider, string redirectUrl);

    /// <summary>Dokončí přihlášení přes Google (po návratu z OAuth).</summary>
    Task<SignInOutcome> ExternalSignInAsync();

    Task SignOutAsync();

    Task<IdentityResult> AcceptInvitationAsync(Guid userId, string token, string password);

    Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken);

    Task<IdentityResult> ResetPasswordAsync(Guid userId, string token, string password);
}

/// <summary>
/// Přihlašovací scénáře. Odpovědi jsou záměrně obecné – nikdy neprozradí,
/// jestli e-mail v systému existuje.
/// </summary>
internal sealed partial class SignInService(
    ChrmSignInManager signInManager,
    UserManager<AppUser> userManager,
    ChrmDbContext db,
    IHttpContextAccessor httpContextAccessor,
    IEmailSender emailSender,
    IOptions<AppOptions> appOptions,
    ILogger<SignInService> logger) : ISignInService
{
    public async Task<SignInOutcome> PasswordSignInAsync(string email, string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return SignInOutcome.Failed;
        }

        // Ukázka: Identity lockout – po 5 chybných pokusech se účet na 15 minut zamkne.
        var result = await signInManager.PasswordSignInAsync(user, password, isPersistent: true, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            LogLockedOut(logger, user.Id);
            return SignInOutcome.LockedOut;
        }

        return result.Succeeded ? SignInOutcome.Success : SignInOutcome.Failed;
    }

    public AuthenticationProperties CreateExternalChallenge(string provider, string redirectUrl) =>
        signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);

    public async Task<SignInOutcome> ExternalSignInAsync()
    {
        var info = await signInManager.GetExternalLoginInfoAsync();
        if (info is null)
        {
            return SignInOutcome.Failed;
        }

        try
        {
            var email = info.Principal.FindFirstValue(ClaimTypes.Email);
            var emailVerified = string.Equals(info.Principal.FindFirstValue(ChrmClaimTypes.EmailVerified), "true", StringComparison.OrdinalIgnoreCase);

            // Google určuje jen totožnost – a jen ověřenému e-mailu věříme.
            if (string.IsNullOrEmpty(email) || !emailVerified)
            {
                LogExternalDenied(logger, "unverified-email");
                return SignInOutcome.Failed;
            }

            var user = await userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey)
                       ?? await userManager.FindByEmailAsync(email);
            if (user is null || !string.Equals(user.NormalizedEmail, userManager.NormalizeEmail(email), StringComparison.Ordinal))
            {
                LogExternalDenied(logger, "not-on-allowlist");
                return SignInOutcome.Failed;
            }

            if (!user.EmailConfirmed)
            {
                // Google e-mail ověřil → potvrzení e-mailu je splněno.
                user.EmailConfirmed = true;
                await userManager.UpdateAsync(user);
            }

            if (!await signInManager.CanSignInAsync(user))
            {
                LogExternalDenied(logger, "not-on-allowlist");
                return SignInOutcome.Failed;
            }

            var logins = await userManager.GetLoginsAsync(user);
            if (!logins.Any(l => l.LoginProvider == info.LoginProvider && l.ProviderKey == info.ProviderKey))
            {
                var linked = await userManager.AddLoginAsync(user, info);
                if (!linked.Succeeded)
                {
                    return SignInOutcome.Failed;
                }
            }

            await signInManager.SignInAsync(user, isPersistent: true, info.LoginProvider);
            return SignInOutcome.Success;
        }
        finally
        {
            await httpContextAccessor.HttpContext!.SignOutAsync(IdentityConstants.ExternalScheme);
        }
    }

    public Task SignOutAsync() => signInManager.SignOutAsync();

    public async Task<IdentityResult> AcceptInvitationAsync(Guid userId, string token, string password)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !await signInManager.IsOnAllowlistAsync(user))
        {
            return InvalidToken();
        }

        var decoded = DecodeToken(token);
        if (decoded is null
            || !await userManager.VerifyUserTokenAsync(user, InvitationTokenProvider.ProviderName, InvitationTokenProvider.Purpose, decoded))
        {
            return InvalidToken();
        }

        var result = user.PasswordHash is null
            ? await userManager.AddPasswordAsync(user, password)
            : await userManager.ResetPasswordAsync(user, await userManager.GeneratePasswordResetTokenAsync(user), password);
        if (!result.Succeeded)
        {
            return result;
        }

        // Odkaz přišel na e-mail → e-mail je ověřený. Změna security stampu zneplatní použitý odkaz.
        user.EmailConfirmed = true;
        await userManager.UpdateAsync(user);
        await userManager.UpdateSecurityStampAsync(user);
        return IdentityResult.Success;
    }

    public async Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null || !await signInManager.IsOnAllowlistAsync(user))
        {
            return; // Záměrně stejná odpověď jako při úspěchu.
        }

        var firstName = await db.People.IgnoreQueryFilters([ChrmDbContext.TenantFilter])
            .Where(p => p.Id == user.PersonId)
            .Select(p => p.FirstName)
            .FirstAsync(cancellationToken);
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = $"{appOptions.Value.PublicBaseUrl.TrimEnd('/')}/reset-password?userId={user.Id:D}&token={WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token))}";

        await emailSender.SendAsync(EmailTemplates.PasswordReset(user.Email!, firstName, link), cancellationToken);
    }

    public async Task<IdentityResult> ResetPasswordAsync(Guid userId, string token, string password)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        var decoded = DecodeToken(token);
        if (user is null || decoded is null)
        {
            return InvalidToken();
        }

        var result = await userManager.ResetPasswordAsync(user, decoded, password);
        if (result.Succeeded)
        {
            // Po resetu hesla se odemkne případně zamčený účet.
            await userManager.SetLockoutEndDateAsync(user, null);
            await userManager.ResetAccessFailedCountAsync(user);
        }

        return result;
    }

    private static string? DecodeToken(string token)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static IdentityResult InvalidToken() =>
        IdentityResult.Failed(new IdentityError { Code = "InvalidToken", Description = "Odkaz je neplatný nebo vypršel." });

    // Logujeme jen Id účtu, nikdy e-mail (žádná osobní data v logu).
    [LoggerMessage(Level = LogLevel.Warning, Message = "Account {UserId} locked out after repeated failed sign-in attempts")]
    private static partial void LogLockedOut(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "External sign-in denied: {Reason}")]
    private static partial void LogExternalDenied(ILogger logger, string reason);
}
