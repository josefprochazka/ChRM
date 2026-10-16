namespace ChRM.Domain.Common;

public abstract class OrganizationScopedEntity : Entity, IOrganizationScoped
{
    /// <summary>Doplňuje ho infrastruktura při uložení podle aktuální organizace.</summary>
    public Guid OrganizationId { get; protected set; }
}
