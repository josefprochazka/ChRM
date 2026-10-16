using ChRM.Domain.People;

namespace ChRM.Application.Abstractions;

/// <summary>
/// Přihlašovací účty (ASP.NET Core Identity) schované za rozhraním – aplikační vrstva
/// na Identity nezávisí a v unit testech se dá mockovat.
/// </summary>
public interface IAccountService
{
    /// <summary>Založí účet pro osobu s přístupem, pokud ještě neexistuje. Nový účet dostane roli Clen.</summary>
    Task<bool> EnsureAccountAsync(Person person, CancellationToken cancellationToken);

    /// <summary>Pošle e-mail s odkazem na nastavení hesla (pro lidi bez Google účtu).</summary>
    Task SendInvitationAsync(Guid personId, CancellationToken cancellationToken);

    /// <summary>Zneplatní všechna přihlášení osoby (změna security stamp) – další request už neprojde.</summary>
    Task InvalidateSessionsAsync(Guid personId, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetRolesAsync(Guid personId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, AccountInfo>> GetAccountsAsync(CancellationToken cancellationToken);

    Task AddToRoleAsync(Guid personId, string role, CancellationToken cancellationToken);

    Task RemoveFromRoleAsync(Guid personId, string role, CancellationToken cancellationToken);

    /// <summary>Počet adminů, kteří se opravdu můžou přihlásit (osoba má přístup a není archivovaná).</summary>
    Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken);
}

public sealed record AccountInfo(
    Guid PersonId,
    IReadOnlyList<string> Roles,
    bool HasPassword,
    bool HasGoogleLogin,
    bool EmailConfirmed,
    bool IsLockedOut);
