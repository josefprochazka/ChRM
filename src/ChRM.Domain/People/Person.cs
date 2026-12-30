using ChRM.Domain.Access;
using ChRM.Domain.Common;
using ChRM.Domain.Services;

namespace ChRM.Domain.People;

/// <summary>
/// Člověk v kostele – člen i nečlen, s účtem i bez (třeba dítě nebo host v rozpisu).
/// Osoba s <see cref="HasAccess"/> je na seznamu povolených; jejím účtem je <see cref="UserId"/>
/// (propojí se sám, když se člověk přihlásí ověřeným e-mailem). Role platí jen v tomto kostele.
/// </summary>
public sealed class Person : OrganizationScopedEntity
{
    public const int NameMaxLength = 100;
    public const int EmailMaxLength = 256;
    public const int PhoneMaxLength = 40;
    public const int NicknameMaxLength = 200;
    public const int CalendarTokenLength = 32;

    private readonly List<PersonService> _services = [];

    private Person()
    {
    }

    public string FirstName { get; private set; } = null!;

    /// <summary>Příjmení může chybět – ve sboru se lidé často znají jen křestním jménem (import ze sheetu).</summary>
    public string LastName { get; private set; } = string.Empty;

    /// <summary>
    /// Jak se člověku říká („Pepík“). Může jich být víc oddělených čárkou: první se ukazuje v rozpisu,
    /// podle všech se poznají jména při importu ze sheetu.
    /// </summary>
    public string? Nickname { get; private set; }

    /// <summary>Ostatní vidí místo jména přezdívku (když ji člověk má). Vypne si to každý sám v nastavení.</summary>
    public bool ShowNickname { get; private set; } = true;

    /// <summary>První z přezdívek oddělených čárkou.</summary>
    public static string? FirstNickname(string? nicknames) =>
        nicknames?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();

    public IReadOnlyList<string> Nicknames =>
        Nickname?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    public string? Email { get; private set; }

    /// <summary>E-mail pro porovnávání (bez mezer, velkými písmeny) – unikátní v rámci kostela.</summary>
    public string? NormalizedEmail { get; private set; }

    public string? Phone { get; private set; }

    public MembershipStatus MembershipStatus { get; private set; }

    /// <summary>Kdy člověk poprvé přišel (noví příchozí).</summary>
    public DateOnly? FirstVisitOn { get; private set; }

    public bool HasAccess { get; private set; }

    /// <summary>Přihlašovací účet propojený s touto osobou (jeden účet = nejvýš jedna osoba v kostele).</summary>
    public Guid? UserId { get; private set; }

    /// <summary>Role v tomto kostele. Prázdné = člověk je uvnitř, ale nic nevidí, dokud mu admin roli nepřidělí.</summary>
    public List<string> Roles { get; private set; } = [];

    /// <summary>Kdy člověk odklikl informaci o tom, jaké údaje o něm kostel vede (GDPR).</summary>
    public DateTimeOffset? PrivacyNoticeSeenAt { get; private set; }

    /// <summary>Tajný kód do odkazu na kalendář (iCal) se službami člověka.</summary>
    public string? CalendarToken { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    /// <summary>Kdy tu člověk naposledy byl (s přesností na pár minut).</summary>
    public DateTimeOffset? LastSeenAt { get; private set; }

    /// <summary>Kam až člověk dočetl společný chat; prázdné = od svého přidání nic.</summary>
    public DateTimeOffset? ChatSeenAt { get; private set; }

    /// <summary>Kam až člověk dočetl chat u čtení Bible.</summary>
    public DateTimeOffset? BibleChatSeenAt { get; private set; }

    /// <summary>Kdy člověk potvrdil, že má všechny role a služby („OK, mám všechno“).</summary>
    public DateTimeOffset? RolesCheckedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>Optimistická souběžnost – dva admini si nepřepíšou změny (zvyšuje ji persistence při každé změně).</summary>
    public uint Version { get; private set; }

    public IReadOnlyCollection<PersonService> Services => _services;

    public bool IsArchived => ArchivedAt is not null;

    public string FullName => string.IsNullOrEmpty(LastName) ? FirstName : $"{FirstName} {LastName}";

    public static Person Create(
        string firstName,
        string? lastName,
        string? email,
        MembershipStatus membershipStatus,
        DateOnly? firstVisitOn,
        DateTimeOffset now,
        string? phone = null)
    {
        var person = new Person { CreatedAt = now };
        person.SetDetails(firstName, lastName, email, phone, membershipStatus, firstVisitOn);
        return person;
    }

    public static string? NormalizeEmail(string? email)
    {
        var trimmed = email?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.ToUpperInvariant();
    }

    public void Update(
        string firstName,
        string? lastName,
        string? email,
        string? phone,
        MembershipStatus membershipStatus,
        DateOnly? firstVisitOn,
        DateTimeOffset now)
    {
        EnsureNotArchived();
        if (UserId is not null && NormalizeEmail(email) != NormalizedEmail)
        {
            throw new DomainException(L.T(
                "E-mail člověka s propojeným účtem nelze změnit. Nejdřív mu odeberte přístup.",
                "The e-mail of a person with a linked account cannot be changed. Revoke their access first."));
        }

        SetDetails(firstName, lastName, email, phone, membershipStatus, firstVisitOn);
        UpdatedAt = now;
    }

    public void SetNickname(string? nickname, DateTimeOffset now)
    {
        Nickname = Guard.Optional(nickname, NicknameMaxLength, L.T("Přezdívka", "Nickname"));
        UpdatedAt = now;
    }

    public void SetShowNickname(bool show, DateTimeOffset now)
    {
        ShowNickname = show;
        UpdatedAt = now;
    }

    /// <summary>Přidá další přezdívku; už zapsaná se nezdvojí.</summary>
    public void AddNickname(string nickname, DateTimeOffset now)
    {
        EnsureNotArchived();
        var added = Guard.Required(nickname, NameMaxLength, L.T("Přezdívka", "Nickname"));
        if (!Nicknames.Contains(added, StringComparer.CurrentCultureIgnoreCase))
        {
            SetNickname(string.Join(", ", Nicknames.Append(added)), now);
        }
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
        if (NormalizedEmail is null && UserId is null)
        {
            throw new DomainException(L.T("Přístup lze dát jen člověku s e-mailem.", "Access can only be granted to a person with an e-mail."));
        }

        // Role se nepřidávají samy – co člověk uvidí, rozhodne admin.
        HasAccess = true;
        UpdatedAt = now;
    }

    /// <summary>Odebrání přístupu – zruší role i propojení s účtem; další požadavek člověka už do kostela neprojde.</summary>
    public void RevokeAccess(DateTimeOffset now)
    {
        HasAccess = false;
        Roles = [];
        UserId = null;
        UpdatedAt = now;
    }

    /// <summary>Propojí osobu s přihlašovacím účtem (ověřený e-mail nebo schválená žádost o vstup).</summary>
    public void LinkUser(Guid userId, DateTimeOffset now)
    {
        EnsureNotArchived();
        if (UserId is { } existing && existing != userId)
        {
            throw new DomainException(L.T("Člověk už je propojený s jiným účtem.", "This person is already linked to another account."));
        }

        UserId = userId;
        UpdatedAt = now;
    }

    public bool HasRole(string role) => HasAccess && Roles.Contains(role, StringComparer.Ordinal);

    /// <summary>
    /// Nastaví uložené role (správce, člen). Hudebník a starší plynou ze služeb – viz <see cref="Access.Roles.Of"/>.
    /// Prázdný seznam = přístup bez role (nečlen).
    /// </summary>
    public void SetRoles(IEnumerable<string> roles, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(roles);
        if (!HasAccess)
        {
            throw new DomainException(L.T("Role lze přidělit jen člověku s přístupem.", "Roles can only be assigned to a person with access."));
        }

        var desired = roles.Distinct(StringComparer.Ordinal).ToList();
        if (desired.FirstOrDefault(r => !Access.Roles.Stored.Contains(r, StringComparer.Ordinal)) is { } unknown)
        {
            throw new DomainException(L.T($"Neznámá role {unknown}.", $"Unknown role {unknown}."));
        }

        // Stabilní pořadí kvůli porovnávání a zobrazení.
        Roles = [.. Access.Roles.Stored.Where(desired.Contains)];
        UpdatedAt = now;
    }

    public void MarkPrivacyNoticeSeen(DateTimeOffset now) => PrivacyNoticeSeenAt ??= now;

    public void MarkRolesChecked(DateTimeOffset now) => RolesCheckedAt ??= now;

    public string EnsureCalendarToken()
    {
        CalendarToken ??= SecureCode.Create(CalendarTokenLength);
        return CalendarToken;
    }

    public string ResetCalendarToken()
    {
        CalendarToken = SecureCode.Create(CalendarTokenLength);
        return CalendarToken;
    }

    /// <summary>Odebrání člověka – zůstává v historii (docházka, rozpis, poznámky), ale ztrácí přístup.</summary>
    public void Archive(DateTimeOffset now)
    {
        RevokeAccess(now);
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
            throw new DomainException(L.T("Služba není aktivní.", "The service is not active."));
        }

        if (_services.Any(s => s.ServiceTypeId == serviceType.Id))
        {
            throw new DomainException(L.T("Člověk už tuto službu má.", "The person already has this service."));
        }

        var assignment = PersonService.Create(Id, serviceType.Id, assignedOn, assignedByPersonId);
        _services.Add(assignment);
        return assignment;
    }

    public bool HasService(Guid serviceTypeId) => _services.Exists(s => s.ServiceTypeId == serviceTypeId);

    public void RemoveService(Guid serviceTypeId)
    {
        var assignment = _services.FirstOrDefault(s => s.ServiceTypeId == serviceTypeId)
            ?? throw new DomainException(L.T("Člověk tuto službu nemá.", "The person does not have this service."));
        _services.Remove(assignment);
    }

    private void SetDetails(
        string firstName,
        string? lastName,
        string? email,
        string? phone,
        MembershipStatus membershipStatus,
        DateOnly? firstVisitOn)
    {
        FirstName = Guard.Required(firstName, NameMaxLength, L.T("Jméno", "First name"));
        LastName = Guard.Optional(lastName, NameMaxLength, L.T("Příjmení", "Last name")) ?? string.Empty;
        Email = Guard.Optional(email, EmailMaxLength, "E-mail");
        NormalizedEmail = NormalizeEmail(Email);
        Phone = Guard.Optional(phone, PhoneMaxLength, L.T("Telefon", "Phone"));
        MembershipStatus = Enum.IsDefined(membershipStatus)
            ? membershipStatus
            : throw new DomainException(L.T("Neplatný štítek členství.", "Invalid membership status."));
        FirstVisitOn = firstVisitOn;
    }

    private void EnsureNotArchived()
    {
        if (IsArchived)
        {
            throw new DomainException(L.T("Člověk je odebraný (archivovaný).", "The person has been removed (archived)."));
        }
    }
}
