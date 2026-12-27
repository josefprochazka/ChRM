using ChRM.Application.People;
using ChRM.Domain.People;

namespace ChRM.Application.Groups;

public sealed record GroupFilter
{
    public string? Search { get; init; }

    /// <summary>„Kdo vede jakou skupinku“ – filtr podle vedoucího.</summary>
    public Guid? LeaderPersonId { get; init; }

    public bool IncludeArchived { get; init; }
}

public sealed record GroupListItemDto(
    Guid Id,
    string Name,
    string? Description,
    DayOfWeek? MeetingDay,
    PersonRefDto Leader,
    int MemberCount,
    bool IsArchived);

/// <param name="MembershipStatus">Štítek a datum vidí jen vedoucí, admin a členové skupinky; ostatní jen jména (null).</param>
public sealed record GroupMemberDto(Guid PersonId, string FirstName, string LastName, MembershipStatus? MembershipStatus, DateOnly? JoinedOn, string? ShownAs)
{
    public string? ShownAs { get; } = Domain.People.Person.FirstNickname(ShownAs);
}

public sealed record GroupDetailDto(
    Guid Id,
    string Name,
    string? Description,
    DayOfWeek? MeetingDay,
    PersonRefDto Leader,
    bool IsArchived,
    IReadOnlyList<GroupMemberDto> Members);

public sealed record GroupAccessInfo(Guid Id, Guid LeaderPersonId, bool IsArchived);

public sealed record UpsertGroupRequest(string Name, string? Description, DayOfWeek? MeetingDay, Guid LeaderPersonId);

public sealed record AddGroupMemberRequest(Guid PersonId, DateOnly? JoinedOn);

// Docházka

public sealed record AttendanceEntryDto(Guid PersonId, DateOnly WeekStart, bool Present);

public sealed record AttendanceMarkDto(Guid PersonId, bool Present);

/// <param name="Week">Libovolný den týdne – uloží se pod pondělí.</param>
public sealed record SaveAttendanceRequest(DateOnly Week, IReadOnlyList<AttendanceMarkDto> Entries);

public sealed record WeekAttendanceRowDto(Guid PersonId, string FirstName, string LastName, bool? Present);

public sealed record WeekAttendanceDto(Guid GroupId, DateOnly WeekStart, IReadOnlyList<WeekAttendanceRowDto> Rows);

/// <param name="Weeks">Pro každý týden z <see cref="AttendanceOverviewDto.Weeks"/>: true/false, null = nezapsáno.</param>
public sealed record AttendancePersonRowDto(Guid PersonId, string FirstName, string LastName, IReadOnlyList<bool?> Weeks, int PresentCount);

public sealed record AttendanceOverviewDto(Guid GroupId, IReadOnlyList<DateOnly> Weeks, IReadOnlyList<AttendancePersonRowDto> People);
