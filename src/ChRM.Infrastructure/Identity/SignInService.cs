using System.Security.Claims;
using System.Text;
using ChRM.Application.Abstractions;
using ChRM.Application.Churches;
using ChRM.Application.Common;
using ChRM.Application.Profile;
using ChRM.Domain.Access;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Seeding;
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
    EmailNotConfirmed,
}

public sealed record RegisterCommand(string FirstName, string? LastName, string Email, string Password, string? Language);

public interface ISignInService
{
    /// <summary>
    /// Založí účet a pošle e-mail s potvrzením. Odpověď je vždy stejná – nevyzradí, jestli e-mail už má účet
    /// (tomu přijde e-mail „účet už máš“).
    /// </summary>
    Task<IdentityResult> RegisterAsync(RegisterCommand command, CancellationToken cancellationToken);

    Task<SignInOutcome> ConfirmEmailAsync(Guid userId, string token, CancellationToken cancellationToken);

    Task ResendConfirmationAsync(string email, CancellationToken cancellationToken);

    Task<SignInOutcome> PasswordSignInAsync(string email, string password, CancellationToken cancellationToken);

    AuthenticationProperties CreateExternalChallenge(string provider, string redirectUrl);

    /// <summary>Dokončí přihlášení přes Google (po návratu z OAuth). Účet se založí sám, Google e-mail ověřil.</summary>
    Task<SignInOutcome> ExternalSignInAsync(CancellationToken cancellationToken);

    Task SignOutAsync();

    Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken);

    Task<IdentityResult> ResetPasswordAsync(Guid userId, string token, string password);
}

/// <summary>
/// Přihlašovací scénáře. Odpovědi jsou záměrně obecné – nikdy neprozradí, jestli e-mail v systému existuje.
/// </summary>
internal sealed partial class SignInService(
    SignInManager<AppUser> signInManager,
    UserManager<AppUser> userManager,
    ChrmDbContext db,
    IChurchDirectory churches,
    IHttpContextAccessor httpContextAccessor,
    IEmailSender emailSender,
    IOptions<AppOptions> appOptions,
    IOptions<BootstrapOptions> bootstrapOptions,
    TimeProvider timeProvider,
    ILogger<SignInService> logger) : ISignInService
{
    public async Task<IdentityResult> RegisterAsync(RegisterCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var email = command.Email.Trim();
        var language = Languages.Normalize(command.Language);

        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            await emailSender.SendAsync(
                EmailTemplates.AlreadyRegistered(email, existing.FirstName, $"{BaseUrl}/login?email={Uri.EscapeDataString(email)}", existing.Language == "en"),
                cancellationToken);
            return IdentityResult.Success;
        }

        var user = new AppUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            FirstName = command.FirstName.Trim(),
            LastName = command.LastName?.Trim() ?? string.Empty,
            Language = language,
            LockoutEnabled = true,
            CreatedAt = timeProvider.GetUtcNow(),
        };

        var result = await userManager.CreateAsync(user, command.Password);
        if (!result.Succeeded)
        {
            // Duplicitu (souběžná registrace) navenek nehlásíme.
            return result.Errors.All(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName))
                ? IdentityResult.Success
                : result;
        }

        await SendConfirmationAsync(user, cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<SignInOutcome> ConfirmEmailAsync(Guid userId, string token, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        var decoded = DecodeToken(token);
        if (user is null || decoded is null)
        {
            return SignInOutcome.Failed;
        }

        if (!user.EmailConfirmed)
        {
            var result = await userManager.ConfirmEmailAsync(user, decoded);
            if (!result.Succeeded)
            {
                return SignInOutcome.Failed;
            }
        }

        // Odkaz z e-mailu rovnou přihlásí – a otevře kostely, kam byl člověk pozvaný.
        await EnsurePlatformAdminAsync(user);
        await churches.LinkInvitationsAsync(user.Id, cancellationToken);
        await signInManager.SignInAsync(user, isPersistent: true);
        return SignInOutcome.Success;
    }

    public async Task ResendConfirmationAsync(string email, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is { EmailConfirmed: false })
        {
            await SendConfirmationAsync(user, cancellationToken);
        }
    }

    public async Task<SignInOutcome> PasswordSignInAsync(string email, string password, CancellationToken cancellationToken)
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

        if (result.IsNotAllowed)
        {
            // Heslo sedí, jen chybí potvrzení e-mailu → pošleme odkaz znovu.
            await SendConfirmationAsync(user, cancellationToken);
            return SignInOutcome.EmailNotConfirmed;
        }

        if (!result.Succeeded)
        {
            return SignInOutcome.Failed;
        }

        if (await churches.LinkInvitationsAsync(user.Id, cancellationToken) > 0)
        {
            await signInManager.RefreshSignInAsync(user);
        }

        return SignInOutcome.Success;
    }

    public AuthenticationProperties CreateExternalChallenge(string provider, string redirectUrl) =>
        signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);

    public async Task<SignInOutcome> ExternalSignInAsync(CancellationToken cancellationToken)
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
            if (user is null)
            {
                user = new AppUser
                {
                    Id = Guid.CreateVersion7(),
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FirstName = info.Principal.FindFirstValue(ClaimTypes.GivenName) ?? email.Split('@')[0],
                    LastName = info.Principal.FindFirstValue(ClaimTypes.Surname) ?? string.Empty,
                    Language = L.IsEnglish ? Languages.English : Languages.Czech,
                    LockoutEnabled = true,
                    CreatedAt = timeProvider.GetUtcNow(),
                };
                if (!(await userManager.CreateAsync(user)).Succeeded)
                {
                    return SignInOutcome.Failed;
                }
            }
            else if (!user.EmailConfirmed)
            {
                // Google e-mail ověřil → potvrzení e-mailu je splněno.
                user.EmailConfirmed = true;
                await userManager.UpdateAsync(user);
            }

            if (await userManager.IsLockedOutAsync(user))
            {
                return SignInOutcome.LockedOut;
            }

            var logins = await userManager.GetLoginsAsync(user);
            if (!logins.Any(l => l.LoginProvider == info.LoginProvider && l.ProviderKey == info.ProviderKey)
                && !(await userManager.AddLoginAsync(user, info)).Succeeded)
            {
                return SignInOutcome.Failed;
            }

            await EnsurePlatformAdminAsync(user);
            await churches.LinkInvitationsAsync(user.Id, cancellationToken);
            await signInManager.SignInAsync(user, isPersistent: true, info.LoginProvider);
            return SignInOutcome.Success;
        }
        finally
        {
            await httpContextAccessor.HttpContext!.SignOutAsync(IdentityConstants.ExternalScheme);
        }
    }

    public Task SignOutAsync() => signInManager.SignOutAsync();

    public async Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return; // Záměrně stejná odpověď jako při úspěchu.
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = $"{BaseUrl}/reset-password?userId={user.Id:D}&token={EncodeToken(token)}";
        await emailSender.SendAsync(EmailTemplates.PasswordReset(user.Email!, user.FirstName, link, user.Language == "en"), cancellationToken);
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
            // Odkaz přišel e-mailem → e-mail je ověřený. Po resetu se odemkne případně zamčený účet.
            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                await userManager.UpdateAsync(user);
            }

            await userManager.SetLockoutEndDateAsync(user, null);
            await userManager.ResetAccessFailedCountAsync(user);

            // Ostatní zařízení se odhlásila, tak ať na ně nechodí ani oznámení.
            await db.PushDevices.Where(d => d.UserId == user.Id).ExecuteDeleteAsync();
        }

        return result;
    }

    private string BaseUrl => appOptions.Value.PublicBaseUrl.TrimEnd('/');

    /// <summary>Správce platformy se určuje e-mailem v konfiguraci – roli dostane, jakmile ověří, že e-mail je jeho.</summary>
    private async Task EnsurePlatformAdminAsync(AppUser user)
    {
        var adminEmail = bootstrapOptions.Value.PlatformAdminEmail;
        if (user.EmailConfirmed
            && !string.IsNullOrWhiteSpace(adminEmail)
            && string.Equals(user.NormalizedEmail, userManager.NormalizeEmail(adminEmail), StringComparison.Ordinal)
            && !await userManager.IsInRoleAsync(user, PlatformRoles.Admin))
        {
            await userManager.AddToRoleAsync(user, PlatformRoles.Admin);
        }
    }

    private async Task SendConfirmationAsync(AppUser user, CancellationToken cancellationToken)
    {
        var token = await userManager.GenerateUserTokenAsync(
            user, EmailConfirmationTokenProvider.ProviderName, UserManager<AppUser>.ConfirmEmailTokenPurpose);
        var link = $"{BaseUrl}/confirm-email?userId={user.Id:D}&token={EncodeToken(token)}";
        await emailSender.SendAsync(EmailTemplates.ConfirmEmail(user.Email!, user.FirstName, link, user.Language == "en"), cancellationToken);
    }

    private static string EncodeToken(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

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
        IdentityResult.Failed(new IdentityError
        {
            Code = "InvalidToken",
            Description = L.T("Odkaz je neplatný nebo vypršel.", "The link is invalid or has expired."),
        });

    // Logujeme jen Id účtu, nikdy e-mail (žádná osobní data v logu).
    [LoggerMessage(Level = LogLevel.Warning, Message = "Account {UserId} locked out after repeated failed sign-in attempts")]
    private static partial void LogLockedOut(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "External sign-in denied: {Reason}")]
    private static partial void LogExternalDenied(ILogger logger, string reason);
}
