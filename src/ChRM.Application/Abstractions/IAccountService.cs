using ChRM.Domain.People;

namespace ChRM.Application.Abstractions;

/// <summary>
/// Přihlašovací účty (ASP.NET Core Identity) schované za rozhraním – aplikační vrstva
/// na Identity nezávisí a v unit testech se dá mockovat.
/// </summary>
public interface IAccountService
{
    /// <summary>
    /// Když už existuje účet s ověřeným e-mailem osoby, propojí ho s ní hned (člověk kostel uvidí po obnovení stránky).
    /// Vrací true, pokud se propojilo.
    /// </summary>
    Task<bool> TryLinkExistingAccountAsync(Person person, CancellationToken cancellationToken);

    /// <summary>Pošle pozvánku do kostela – odkaz na registraci / přihlášení s předvyplněným e-mailem.</summary>
    Task SendChurchInvitationAsync(Person person, CancellationToken cancellationToken);

    /// <summary>Dá člověku vědět e-mailem, že ho admin přijal do kostela (když e-mail nejde odeslat, nic se neděje).</summary>
    Task NotifyJoinApprovedAsync(Guid userId, string churchName, CancellationToken cancellationToken);

    /// <summary>Dá správcům kostela vědět e-mailem, že někdo žádá o role nebo štítky (když e-mail nejde odeslat, žádost platí dál).</summary>
    Task NotifyRolesRequestedAsync(Person requester, IReadOnlyList<string> roleNames, CancellationToken cancellationToken);

    /// <summary>Dá žadateli vědět e-mailem, jak správce rozhodl (když e-mail nejde odeslat, rozhodnutí platí dál).</summary>
    Task NotifyRolesDecidedAsync(Person requester, IReadOnlyList<string> roleNames, bool approved, CancellationToken cancellationToken);

    /// <summary>Stav účtů propojených s lidmi aktuálního kostela (klíč = Id osoby).</summary>
    Task<IReadOnlyDictionary<Guid, AccountInfo>> GetAccountsAsync(CancellationToken cancellationToken);

    /// <summary>Jazyk účtu (pro e-maily) – „cs“ nebo „en“.</summary>
    Task<string?> GetLanguageAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed record AccountInfo(
    Guid PersonId,
    bool HasPassword,
    bool HasGoogleLogin,
    bool EmailConfirmed,
    bool IsLockedOut);
