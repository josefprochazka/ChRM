using ChRM.Domain.Common;
using ChRM.Domain.Services;

namespace ChRM.Domain.People;

/// <summary>
/// Člověk ve společenství – člen i nečlen. Osoba s <see cref="HasAccess"/> je na seznamu
/// povolených a může se přihlásit (Google nebo heslo jen ověřují totožnost).
/// </summary>
public sealed class Person : OrganizationScopedEntity
{
    public const int NameMaxLength = 100;
    public const int EmailMaxLength = 256;

    private readonly List<PersonService> _services = [];

    private Person()
    {
    }

    public string FirstName { get; private set; } = null!;

    public string LastName { get; private set; } = null!;

    public string? Email { get; private set; }

    /// <summary>E-mail pro porovnávání (bez mezer, velkými písmeny) – unikátní v rámci organizace.</summary>
    public string? NormalizedEmail { get; private set; }

    public MembershipStatus MembershipStatus { get; private set; }

    /// <summary>Kdy člověk poprvé přišel (noví příchozí).</summary>
    public DateOnly? FirstVisitOn { get; private set; }

    public bool HasAccess { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>Optimistická souběžnost – dva admini si nepřepíšou změny.</summary>
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<PersonService> Services => _services;

    public bool IsArchived => ArchivedAt is not null;

    public string FullName => $"{FirstName} {LastName}";

    public static Person Create(
        string firstName,
        string lastName,
        string? email,
        MembershipStatus membershipStatus,
        DateOnly? firstVisitOn,
        DateTimeOffset now)
    {
        var person = new Person { CreatedAt = now };
        person.SetDetails(firstName, lastName, email, membershipStatus, firstVisitOn);
        return person;
    }

    public static string? NormalizeEmail(string? email)
    {
        var trimmed = email?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.ToUpperInvariant();
    }

    public void Update(
        string firstName,
        string lastName,
        string? email,
        MembershipStatus membershipStatus,
        DateOnly? firstVisitOn,
        DateTimeOffset now)
    {
        EnsureNotArchived();
        if (HasAccess && NormalizeEmail(email) != NormalizedEmail)
        {
            throw new DomainException("E-mail člověka s přístupem nelze změnit. Nejdřív mu odeberte přístup.");
        }

        SetDetails(firstName, lastName, email, membershipStatus, firstVisitOn);
        UpdatedAt = now;
    }

    /// <summary>Doplní jen chybějící údaje – opakovaný import nic nepřepisuje.</summary>
    public bool FillMissing(string? email, DateOnly? firstVisitOn, DateTimeOffset now)
    {
        var changed = false;
        if (Email is null && NormalizeEmail(email) is not null)
        {
            Email = Guard.Optional(email, EmailMaxLength, "E-mail");
            NormalizedEmail = NormalizeEmail(Email);
            changed = true;
        }

        if (FirstVisitOn is null && firstVisitOn is not null)
        {
            FirstVisitOn = firstVisitOn;
            changed = true;
        }

        if (changed)
        {
            UpdatedAt = now;
        }

        return changed;
    }

    public void GrantAccess(DateTimeOffset now)
    {
        EnsureNotArchived();
        if (NormalizedEmail is null)
        {
            throw new DomainException("Přístup lze dát jen člověku s e-mailem.");
        }

        HasAccess = true;
        UpdatedAt = now;
    }

    public void RevokeAccess(DateTimeOffset now)
    {
        HasAccess = false;
        UpdatedAt = now;
    }

    /// <summary>Odebrání člověka – zůstává v historii (docházka, poznámky), ale ztrácí přístup.</summary>
    public void Archive(DateTimeOffset now)
    {
        HasAccess = false;
        ArchivedAt = now;
        UpdatedAt = now;
    }

    public void Restore(DateTimeOffset now)
    {
        ArchivedAt = null;
        UpdatedAt = now;
    }

    // Ukázka: EF Core many-to-many s daty navíc – služby přes explicitní join entitu PersonService.
    public PersonService AssignService(ServiceType serviceType, DateOnly assignedOn, Guid assignedByPersonId)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        EnsureNotArchived();
        if (!serviceType.IsActive)
        {
            throw new DomainException("Služba není aktivní.");
        }

        if (_services.Any(s => s.ServiceTypeId == serviceType.Id))
        {
            throw new DomainException("Člověk už tuto službu má.");
        }

        var assignment = PersonService.Create(Id, serviceType.Id, assignedOn, assignedByPersonId);
        _services.Add(assignment);
        return assignment;
    }

    public void RemoveService(Guid serviceTypeId)
    {
        var assignment = _services.FirstOrDefault(s => s.ServiceTypeId == serviceTypeId)
            ?? throw new DomainException("Člověk tuto službu nemá.");
        _services.Remove(assignment);
    }

    private void SetDetails(
        string firstName,
        string lastName,
        string? email,
        MembershipStatus membershipStatus,
        DateOnly? firstVisitOn)
    {
        FirstName = Guard.Required(firstName, NameMaxLength, "Jméno");
        LastName = Guard.Required(lastName, NameMaxLength, "Příjmení");
        Email = Guard.Optional(email, EmailMaxLength, "E-mail");
        NormalizedEmail = NormalizeEmail(Email);
        MembershipStatus = Enum.IsDefined(membershipStatus)
            ? membershipStatus
            : throw new DomainException("Neplatný štítek členství.");
        FirstVisitOn = firstVisitOn;
    }

    private void EnsureNotArchived()
    {
        if (IsArchived)
        {
            throw new DomainException("Člověk je odebraný (archivovaný).");
        }
    }
}
