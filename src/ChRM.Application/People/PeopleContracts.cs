using ChRM.Domain.People;
using ChRM.Domain.Services;

namespace ChRM.Application.People;

// Ukázka: DTO jako immutable recordy – API nikdy nevrací entity, jen to, co klient smí vidět.
public sealed record ServiceTagDto(Guid Id, string Code, string Name, ServiceKind Kind, string Color);

/// <param name="ShownAs">Přezdívka, když se jí člověk nechává ukazovat ostatním; jinak null = jméno a příjmení.</param>
public sealed record PersonRefDto(Guid Id, string FirstName, string LastName, string? ShownAs = null)
{
    public string? ShownAs { get; } = Person.FirstNickname(ShownAs);
}

/// <summary>Řádek seznamu lidí. <see cref="Email"/> je null, pokud uživatel nemá právo na detail.</summary>
public sealed record PersonListItemDto(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    MembershipStatus MembershipStatus,
    DateOnly? FirstVisitOn,
    bool HasAccess,
    bool HasAccount,
    bool IsArchived,
    IReadOnlyList<ServiceTagDto> Services,
    string? Nickname);

public sealed record PersonServiceDto(Guid ServiceTypeId, string Code, string Name, ServiceKind Kind, string Color, DateOnly AssignedOn);

public sealed record PersonGroupDto(Guid GroupId, string Name, bool IsLeader, DateOnly? JoinedOn);

public sealed record PersonDetailDto(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    MembershipStatus MembershipStatus,
    DateOnly? FirstVisitOn,
    bool HasAccess,
    bool HasAccount,
    IReadOnlyList<string> Roles,
    bool IsArchived,
    DateTimeOffset CreatedAt,
    string Version,
    IReadOnlyList<PersonServiceDto> Services,
    IReadOnlyList<PersonGroupDto> Groups,
    IReadOnlyList<PersonRefDto> Caregivers,
    string? Nickname);

public sealed record PersonFilter
{
    public string? Search { get; init; }

    public MembershipStatus? Membership { get; init; }

    public Guid? ServiceTypeId { get; init; }

    public Guid? GroupId { get; init; }

    public bool? HasAccess { get; init; }

    /// <summary>Noví příchozí – první návštěva od tohoto data.</summary>
    public DateOnly? FirstVisitFrom { get; init; }

    public bool IncludeArchived { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 50;

    internal bool UsesDetailFilters => GroupId is not null || HasAccess is not null || FirstVisitFrom is not null;
}

public sealed record CreatePersonRequest(
    string FirstName,
    string? LastName,
    string? Email,
    string? Phone,
    MembershipStatus MembershipStatus,
    DateOnly? FirstVisitOn);

/// <param name="Version">Verze z detailu – ochrana proti přepsání souběžné změny.</param>
public sealed record UpdatePersonRequest(
    string FirstName,
    string? LastName,
    string? Email,
    string? Phone,
    MembershipStatus MembershipStatus,
    DateOnly? FirstVisitOn,
    string Version,
    string? Nickname = null);

public sealed record AssignServiceRequest(Guid ServiceTypeId, DateOnly? AssignedOn);
