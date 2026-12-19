using ChRM.Domain.Common;

namespace ChRM.Domain.Organizations;

public enum JoinRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
}

/// <summary>
/// Žádost o vstup do kostela přes pozvánkový odkaz. Jméno a e-mail se kopírují z účtu,
/// aby admin věděl, koho schvaluje. Po schválení vznikne (nebo se propojí) osoba s přístupem.
/// </summary>
public sealed class JoinRequest : OrganizationScopedEntity
{
    public const int MessageMaxLength = 500;

    private JoinRequest()
    {
    }

    public Guid UserId { get; private set; }

    public string FirstName { get; private set; } = null!;

    public string LastName { get; private set; } = string.Empty;

    public string Email { get; private set; } = null!;

    public string? Message { get; private set; }

    public JoinRequestStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public Guid? DecidedByPersonId { get; private set; }

    /// <summary>Osoba, se kterou se účet po schválení propojil.</summary>
    public Guid? PersonId { get; private set; }

    /// <summary>
    /// Žadatel sám uvedl „to jsem já“ u osoby, která už v seznamu je (třeba z rozpisu).
    /// Je to jen návrh – propojení vždy potvrzuje admin, jinak by se kdokoli mohl vydávat za kohokoli.
    /// </summary>
    public Guid? ClaimedPersonId { get; private set; }

    public static JoinRequest Create(Guid userId, string firstName, string? lastName, string email, string? message, DateTimeOffset now, Guid? claimedPersonId = null) =>
        new()
        {
            UserId = userId,
            ClaimedPersonId = claimedPersonId,
            FirstName = Guard.Required(firstName, People.Person.NameMaxLength, L.T("Jméno", "First name")),
            LastName = Guard.Optional(lastName, People.Person.NameMaxLength, L.T("Příjmení", "Last name")) ?? string.Empty,
            Email = Guard.Required(email, People.Person.EmailMaxLength, "E-mail"),
            Message = Guard.Optional(message, MessageMaxLength, L.T("Zpráva", "Message")),
            Status = JoinRequestStatus.Pending,
            CreatedAt = now,
        };

    public void Approve(Guid personId, Guid decidedByPersonId, DateTimeOffset now)
    {
        EnsurePending();
        Status = JoinRequestStatus.Approved;
        PersonId = personId;
        DecidedByPersonId = decidedByPersonId;
        DecidedAt = now;
    }

    public void Reject(Guid decidedByPersonId, DateTimeOffset now)
    {
        EnsurePending();
        Status = JoinRequestStatus.Rejected;
        DecidedByPersonId = decidedByPersonId;
        DecidedAt = now;
    }

    private void EnsurePending()
    {
        if (Status != JoinRequestStatus.Pending)
        {
            throw new DomainException(L.T("Žádost už je vyřízená.", "The request has already been decided."));
        }
    }
}
