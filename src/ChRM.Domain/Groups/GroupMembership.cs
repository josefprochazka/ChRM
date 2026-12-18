using ChRM.Domain.Common;
using ChRM.Domain.People;

namespace ChRM.Domain.Groups;

/// <summary>Členství ve skupince s historií (od – do).</summary>
public sealed class GroupMembership : OrganizationScopedEntity
{
    private GroupMembership()
    {
    }

    public Guid GroupId { get; private set; }

    public Guid PersonId { get; private set; }

    public Person Person { get; private set; } = null!;

    public DateOnly JoinedOn { get; private set; }

    public DateOnly? LeftOn { get; private set; }

    public bool IsActive => LeftOn is null;

    internal static GroupMembership Create(Guid groupId, Guid personId, DateOnly joinedOn) =>
        new() { GroupId = groupId, PersonId = personId, JoinedOn = joinedOn };

    internal void End(DateOnly leftOn) =>
        LeftOn = leftOn >= JoinedOn ? leftOn : throw new DomainException(L.T("Datum odchodu je před datem příchodu.", "The leaving date is before the joining date."));
}
