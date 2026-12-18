namespace ChRM.Application.Platform;

/// <summary>
/// Kostel z pohledu správce platformy – jen počty, žádná jména ani jiné údaje lidí
/// (vyznání je citlivý údaj, správce platformy data kostelů nečte).
/// </summary>
public sealed record PlatformChurchDto(
    Guid Id,
    string Name,
    string? City,
    DateTimeOffset CreatedAt,
    bool IsBlocked,
    int MembersWithAccess,
    int PeopleCount);

public sealed record PlatformOverviewDto(int Users, int Churches, IReadOnlyList<PlatformChurchDto> Items);

public interface IPlatformAdminService
{
    Task<PlatformOverviewDto> GetOverviewAsync(CancellationToken cancellationToken);

    Task SetBlockedAsync(Guid churchId, bool blocked, CancellationToken cancellationToken);

    /// <summary>Nevratně smaže kostel a všechna jeho data (GDPR výmaz, spam).</summary>
    Task DeleteAsync(Guid churchId, CancellationToken cancellationToken);
}
