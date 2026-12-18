using ChRM.Domain.Common;
using ChRM.Domain.People;

namespace ChRM.Domain.Groups;

/// <summary>
/// Skupinka, která se pravidelně schází. Vedoucí je obyčejná osoba (odkaz), ne zvláštní typ člověka.
/// </summary>
public sealed class SmallGroup : OrganizationScopedEntity
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 1000;

    private readonly List<GroupMembership> _memberships = [];

    private SmallGroup()
    {
    }

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public DayOfWeek? MeetingDay { get; private set; }

    public Guid LeaderPersonId { get; private set; }

    public Person Leader { get; private set; } = null!;

    public DateTimeOffset? ArchivedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<GroupMembership> Memberships => _memberships;

    public bool IsArchived => ArchivedAt is not null;

    public static SmallGroup Create(string name, string? description, DayOfWeek? meetingDay, Guid leaderPersonId, DateTimeOffset now)
    {
        var group = new SmallGroup { CreatedAt = now };
        group.Update(name, description, meetingDay, leaderPersonId);
        return group;
    }

    public bool IsLedBy(Guid personId) => LeaderPersonId == personId;

    public void Update(string name, string? description, DayOfWeek? meetingDay, Guid leaderPersonId)
    {
        Name = Guard.Required(name, NameMaxLength, L.T("Název skupinky", "Group name"));
        Description = Guard.Optional(description, DescriptionMaxLength, L.T("Popis", "Description"));
        MeetingDay = meetingDay is null || Enum.IsDefined(meetingDay.Value)
            ? meetingDay
            : throw new DomainException(L.T("Neplatný den setkávání.", "Invalid meeting day."));
        LeaderPersonId = leaderPersonId != Guid.Empty
            ? leaderPersonId
            : throw new DomainException(L.T("Skupinka musí mít vedoucího.", "A group must have a leader."));
    }

    public GroupMembership AddMember(Guid personId, DateOnly joinedOn)
    {
        EnsureNotArchived();
        if (_memberships.Any(m => m.PersonId == personId && m.IsActive))
        {
            throw new DomainException(L.T("Člověk už ve skupince je.", "The person is already in the group."));
        }

        var membership = GroupMembership.Create(Id, personId, joinedOn);
        _memberships.Add(membership);
        return membership;
    }

    public void RemoveMember(Guid personId, DateOnly leftOn)
    {
        var membership = _memberships.FirstOrDefault(m => m.PersonId == personId && m.IsActive)
            ?? throw new DomainException(L.T("Člověk ve skupince není.", "The person is not in the group."));
        membership.End(leftOn);
    }

    public void Archive(DateTimeOffset now) => ArchivedAt = now;

    private void EnsureNotArchived()
    {
        if (IsArchived)
        {
            throw new DomainException(L.T("Skupinka je archivovaná.", "The group is archived."));
        }
    }
}
