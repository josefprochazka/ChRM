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
        Name = Guard.Required(name, NameMaxLength, "Název skupinky");
        Description = Guard.Optional(description, DescriptionMaxLength, "Popis");
        MeetingDay = meetingDay is null || Enum.IsDefined(meetingDay.Value)
            ? meetingDay
            : throw new DomainException("Neplatný den setkávání.");
        LeaderPersonId = leaderPersonId != Guid.Empty
            ? leaderPersonId
            : throw new DomainException("Skupinka musí mít vedoucího.");
    }

    public GroupMembership AddMember(Guid personId, DateOnly joinedOn)
    {
        EnsureNotArchived();
        if (_memberships.Any(m => m.PersonId == personId && m.IsActive))
        {
            throw new DomainException("Člověk už ve skupince je.");
        }

        var membership = GroupMembership.Create(Id, personId, joinedOn);
        _memberships.Add(membership);
        return membership;
    }

    public void RemoveMember(Guid personId, DateOnly leftOn)
    {
        var membership = _memberships.FirstOrDefault(m => m.PersonId == personId && m.IsActive)
            ?? throw new DomainException("Člověk ve skupince není.");
        membership.End(leftOn);
    }

    public void Archive(DateTimeOffset now) => ArchivedAt = now;

    private void EnsureNotArchived()
    {
        if (IsArchived)
        {
            throw new DomainException("Skupinka je archivovaná.");
        }
    }
}
