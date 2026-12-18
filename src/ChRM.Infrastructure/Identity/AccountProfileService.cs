using ChRM.Application.Abstractions;
using ChRM.Application.Churches;
using ChRM.Application.Common;
using ChRM.Application.Profile;
using ChRM.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Identity;

/// <summary>Přístup k vlastnímu AI klíči přihlášeného (pro budoucí komentáře / čtecí plán). Jen na serveru.</summary>
public interface IAiKeyStore
{
    Task<(string Provider, string Key)?> GetAsync(Guid userId, CancellationToken cancellationToken);
}

internal sealed class AccountProfileService(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    ChrmDbContext db,
    ICurrentUser currentUser,
    IChurchDirectory churches,
    IMeService me,
    IDataProtectionProvider dataProtection) : IAccountProfileService, IAiKeyStore
{
    // Ukázka: ASP.NET Core Data Protection – citlivý údaj (API klíč) se v databázi ukládá šifrovaně.
    private const string AiKeyPurpose = "ChRM.AiKey.v1";

    public async Task<MeDto> GetMeAsync(CancellationToken cancellationToken)
    {
        var user = await GetUserAsync();
        var hasGoogle = await db.UserLogins.AnyAsync(l => l.UserId == user.Id && l.LoginProvider == AccountService.GoogleProvider, cancellationToken);

        return new MeDto(
            user.Id,
            user.Email!,
            user.FirstName,
            user.LastName,
            user.Language,
            currentUser.IsPlatformAdmin,
            user.PasswordHash is not null,
            hasGoogle,
            user.AiKeyProvider is null ? null : new AiKeyDto(user.AiKeyProvider, user.AiKeyHint ?? string.Empty),
            await churches.ListMineAsync(cancellationToken),
            currentUser.IsAuthenticated ? await me.GetChurchAsync(cancellationToken) : null);
    }

    public async Task UpdateProfileAsync(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await GetUserAsync();
        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName?.Trim() ?? string.Empty;
        EnsureSucceeded(await userManager.UpdateAsync(user));
    }

    public async Task SetLanguageAsync(SetLanguageRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await GetUserAsync();
        user.Language = Languages.Normalize(request.Language);
        EnsureSucceeded(await userManager.UpdateAsync(user));
    }

    public async Task<AiKeyDto> SetAiKeyAsync(SetAiKeyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var key = request.Key.Trim();
        var user = await GetUserAsync();
        user.AiKeyProtected = dataProtection.CreateProtector(AiKeyPurpose).Protect(key);
        user.AiKeyProvider = DetectProvider(key);
        user.AiKeyHint = "…" + key[^4..];
        EnsureSucceeded(await userManager.UpdateAsync(user));
        return new AiKeyDto(user.AiKeyProvider, user.AiKeyHint);
    }

    public async Task RemoveAiKeyAsync(CancellationToken cancellationToken)
    {
        var user = await GetUserAsync();
        user.AiKeyProtected = null;
        user.AiKeyProvider = null;
        user.AiKeyHint = null;
        EnsureSucceeded(await userManager.UpdateAsync(user));
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await GetUserAsync();

        // Kdo se dosud přihlašoval jen přes Google, si heslo může přidat bez starého.
        var result = user.PasswordHash is null
            ? await userManager.AddPasswordAsync(user, request.NewPassword)
            : await userManager.ChangePasswordAsync(user, request.CurrentPassword ?? string.Empty, request.NewPassword);
        EnsureSucceeded(result);

        // Změna hesla mění security stamp → odhlásí ostatní zařízení; tohle necháme přihlášené.
        await signInManager.RefreshSignInAsync(user);
    }

    public async Task<(string Provider, string Key)?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.AiKeyProtected != null)
            .Select(u => new { u.AiKeyProtected, u.AiKeyProvider })
            .FirstOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            return null;
        }

        try
        {
            return (user.AiKeyProvider!, dataProtection.CreateProtector(AiKeyPurpose).Unprotect(user.AiKeyProtected!));
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null; // Klíče Data Protection se změnily – klíč je třeba zadat znovu.
        }
    }

    internal static string DetectProvider(string key) =>
        key.StartsWith("sk-ant-", StringComparison.Ordinal) ? "claude"
        : key.StartsWith("AIza", StringComparison.Ordinal) ? "gemini"
        : key.StartsWith("sk-", StringComparison.Ordinal) ? "openai"
        : "other";

    private async Task<AppUser> GetUserAsync()
    {
        if (!currentUser.IsSignedIn)
        {
            throw new ForbiddenAccessException();
        }

        return await userManager.FindByIdAsync(currentUser.UserId.ToString()) ?? throw new ForbiddenAccessException();
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new DomainException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
