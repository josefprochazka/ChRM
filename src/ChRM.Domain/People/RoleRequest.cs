using ChRM.Domain.Common;
using ChRM.Domain.Services;

namespace ChRM.Domain.People;

public enum RoleRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
}

/// <summary>
/// Člověk si sám řekne o roli nebo štítek („jsem hudebník“, „dělám zvukaře“). Dokud to správce neschválí, nic tím nezíská.
/// <see cref="Code"/> je role uložená u osoby (Člen, Správce), nebo kód štítku (<see cref="ServiceType.Code"/>).
/// </summary>
public sealed class RoleRequest : OrganizationScopedEntity
{
    private RoleRequest()
    {
    }

    public Guid PersonId { get; private set; }

    public string Code { get; private set; } = null!;

    public RoleRequestStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public Guid? DecidedByPersonId { get; private set; }

    public static RoleRequest Create(Guid personId, string code, DateTimeOffset now) =>
        new() { PersonId = personId, Code = Guard.Required(code, ServiceType.CodeMaxLength, "Role"), CreatedAt = now };

    public void Decide(bool approved, Guid decidedByPersonId, DateTimeOffset now)
    {
        if (Status != RoleRequestStatus.Pending)
        {
            throw new DomainException(L.T("Žádost už je vyřízená.", "The request has already been decided."));
        }

        Status = approved ? RoleRequestStatus.Approved : RoleRequestStatus.Rejected;
        DecidedByPersonId = decidedByPersonId;
        DecidedAt = now;
    }
}
