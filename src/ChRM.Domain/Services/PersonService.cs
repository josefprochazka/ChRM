using ChRM.Domain.Common;

namespace ChRM.Domain.Services;

/// <summary>Přidělená služba – vazba osoba ↔ služba s datem přiřazení.</summary>
public sealed class PersonService : IOrganizationScoped
{
    private PersonService()
    {
    }

    public Guid OrganizationId { get; private set; }

    public Guid PersonId { get; private set; }

    public Guid ServiceTypeId { get; private set; }

    public ServiceType ServiceType { get; private set; } = null!;

    public DateOnly AssignedOn { get; private set; }

    public Guid AssignedByPersonId { get; private set; }

    internal static PersonService Create(Guid personId, Guid serviceTypeId, DateOnly assignedOn, Guid assignedByPersonId) =>
        new()
        {
            PersonId = personId,
            ServiceTypeId = serviceTypeId,
            AssignedOn = assignedOn,
            AssignedByPersonId = assignedByPersonId,
        };
}
