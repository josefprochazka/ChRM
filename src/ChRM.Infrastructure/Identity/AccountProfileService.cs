using ChRM.Application.Abstractions;
using ChRM.Application.Bible;
using ChRM.Application.Churches;
using ChRM.Application.Common;
using ChRM.Application.Profile;
using ChRM.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Identity;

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
    private const string Claude = "claude";
    private const string Gemini = "gemini";

    public async Task<MeDto> GetMeAsync(CancellationToken cancellationToken)
    {
        var user = await GetUserAsync();
        var mine = await churches.ListMineAsync(cancellationToken);
        if (currentUser.IsViewAs)
        {
            // Správce vidí, co člověk vidí v kostele – ne jak se přihlašuje, jeho klíč ani v jakých je jiných kostelech.
            return new MeDto(
                user.Id, user.Email!, user.FirstName, user.LastName, user.Language, false, false, false, null,
                [.. mine.Where(c => c.IsCurrent)], await me.GetChurchAsync(cancellationToken));
        }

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
            user.AiKeyProvider is null ? null : new AiKeyDto(user.AiKeyProvider, user.AiKeyHint ?? string.Empty, user.AiKeyShared),
            mine,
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
        var provider = DetectProvider(key) ?? throw new DomainException(L.T(
            "Tenhle klíč neznám. Funguje klíč Google Gemini (začíná AIza nebo AQ.) nebo Claude (začíná sk-ant-).",
            "I do not know this key. Use a Google Gemini key (starts with AIza or AQ.) or a Claude key (starts with sk-ant-)."));
        var user = await GetUserAsync();
        user.AiKeyProtected = dataProtection.CreateProtector(AiKeyPurpose).Protect(key);
        user.AiKeyProvider = provider;
        user.AiKeyShared = false;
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
        user.AiKeyShared = false;
        EnsureSucceeded(await userManager.UpdateAsync(user));
    }

    public async Task ShareAiKeyAsync(bool shared, CancellationToken cancellationToken)
    {
        var user = await GetUserAsync();
        if (shared && (!currentUser.IsPlatformAdmin || user.AiKeyProvider != Gemini))
        {
            throw new DomainException(L.T("Nabídnout ostatním jde jen klíč Google Gemini.", "Only a Google Gemini key can be offered to others."));
        }

        user.AiKeyShared = shared;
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

    public async Task<AiKeyChoice?> FindAsync(Guid userId, CancellationToken cancellationToken)
    {
        var rows = await db.Users.AsNoTracking()
            .Where(u => u.AiKeyProtected != null && (u.Id == userId || u.AiKeyShared) && (u.AiKeyProvider == Claude || u.AiKeyProvider == Gemini))
            .Select(u => new { u.Id, u.AiKeyProtected, u.AiKeyProvider })
            .ToListAsync(cancellationToken);
        foreach (var row in rows.OrderByDescending(r => r.Id == userId))
        {
            try
            {
                return new AiKeyChoice(row.AiKeyProvider!, dataProtection.CreateProtector(AiKeyPurpose).Unprotect(row.AiKeyProtected!), row.Id != userId);
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                // Klíče Data Protection se změnily – tenhle je třeba zadat znovu.
            }
        }

        return null;
    }

    internal static string? DetectProvider(string key) =>
        key.StartsWith("sk-ant-", StringComparison.Ordinal) ? Claude
        : key.StartsWith("AIza", StringComparison.Ordinal) || key.StartsWith("AQ.", StringComparison.Ordinal) ? Gemini
        : null;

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
