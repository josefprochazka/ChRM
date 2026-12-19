namespace ChRM.Application.Churches;

/// <summary>
/// Operace přes víc kostelů najednou (účet, který ještě v kostele není nebo je jich ve více).
/// Implementace je v Infrastructure, protože musí vědomě obejít filtr „jen data aktuálního kostela“.
/// </summary>
public interface IChurchDirectory
{
    Task<IReadOnlyList<MyChurchDto>> ListMineAsync(CancellationToken cancellationToken);

    /// <summary>Založí kostel s výchozími službami a rozpisem; zakladatel se stane adminem a kostel se mu otevře.</summary>
    Task<MyChurchDto> CreateAsync(CreateChurchRequest request, CancellationToken cancellationToken);

    Task SwitchAsync(Guid churchId, CancellationToken cancellationToken);

    Task<InviteInfoDto> GetInviteInfoAsync(string inviteCode, CancellationToken cancellationToken);

    Task<JoinResultDto> JoinAsync(string inviteCode, JoinChurchRequest request, CancellationToken cancellationToken);

    /// <summary>„Nejste to vy?“ – lidé bez účtu, jejichž jméno odpovídá zadanému (nejvýš 5).</summary>
    Task<IReadOnlyList<PersonSuggestionDto>> SuggestPeopleAsync(string inviteCode, string name, CancellationToken cancellationToken);

    /// <summary>Propojí účet s osobami, které admini pozvali na jeho ověřený e-mail. Vrací počet nově propojených.</summary>
    Task<int> LinkInvitationsAsync(Guid userId, CancellationToken cancellationToken);
}
