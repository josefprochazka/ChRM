using ChRM.Domain.Common;
using ChRM.Domain.People;

namespace ChRM.Domain.Notes;

/// <summary>„Kdo se mu věnuje“ – přiřazení člena k člověku, s historií.</summary>
public sealed class CareAssignment : OrganizationScopedEntity
{
    private CareAssignment()
    {
    }

    public Guid PersonId { get; private set; }

    public Guid CaregiverPersonId { get; private set; }

    public Person Caregiver { get; private set; } = null!;

    public DateOnly AssignedOn { get; private set; }

    public DateOnly? EndedOn { get; private set; }

    public bool IsActive => EndedOn is null;

    public static CareAssignment Create(Guid personId, Guid caregiverPersonId, DateOnly assignedOn) =>
        personId == caregiverPersonId
            ? throw new DomainException("Člověk se nemůže věnovat sám sobě.")
            : new() { PersonId = personId, CaregiverPersonId = caregiverPersonId, AssignedOn = assignedOn };

    public void End(DateOnly endedOn)
    {
        if (!IsActive)
        {
            throw new DomainException("Přiřazení už je ukončené.");
        }

        EndedOn = endedOn >= AssignedOn ? endedOn : throw new DomainException("Datum ukončení je před datem přiřazení.");
    }
}
