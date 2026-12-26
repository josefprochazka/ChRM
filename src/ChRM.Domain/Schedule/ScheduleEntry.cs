using ChRM.Domain.Common;
using ChRM.Domain.People;

namespace ChRM.Domain.Schedule;

/// <summary>
/// Buňka rozpisu: den × sloupec. Obsahuje lidi (kdo slouží) a/nebo text (písně, poznámka „St: Dan“).
/// </summary>
public sealed class ScheduleEntry : OrganizationScopedEntity
{
    public const int TextMaxLength = 1000;
    public const int MaxPeople = 10;

    private readonly List<ScheduleEntryPerson> _people = [];

    private ScheduleEntry()
    {
    }

    public Guid DayId { get; private set; }

    public Guid ColumnId { get; private set; }

    public string? Text { get; private set; }

    /// <summary>Co bylo v buňce sheetu při posledním importu – podle toho se pozná, že se v sheetu něco změnilo.</summary>
    public string? ImportedText { get; private set; }

    public IReadOnlyCollection<ScheduleEntryPerson> People => _people;

    public bool IsEmpty => _people.Count == 0 && Text is null;

    internal static ScheduleEntry Create(Guid dayId, Guid columnId) => new() { DayId = dayId, ColumnId = columnId };

    public void SetText(string? text) => Text = Guard.Optional(text, TextMaxLength, L.T("Text", "Text"));

    public void MarkImported(string raw) => ImportedText = Guard.Required(raw, TextMaxLength, L.T("Text", "Text"));

    /// <summary>
    /// Nastaví lidi v buňce v daném pořadí. Kdo zůstává, si ponechá příznak „nemůžu“; nově přidaný ho nemá.
    /// </summary>
    public void SetPeople(IReadOnlyList<Guid> personIds)
    {
        ArgumentNullException.ThrowIfNull(personIds);
        var distinct = personIds.Distinct().ToList();
        if (distinct.Count > MaxPeople)
        {
            throw new DomainException(L.T($"V jedné buňce může být nejvýš {MaxPeople} lidí.", $"A cell can hold at most {MaxPeople} people."));
        }

        _people.RemoveAll(p => !distinct.Contains(p.PersonId));
        for (var index = 0; index < distinct.Count; index++)
        {
            var existing = _people.FirstOrDefault(p => p.PersonId == distinct[index]);
            if (existing is null)
            {
                _people.Add(ScheduleEntryPerson.Create(Id, distinct[index], index));
            }
            else
            {
                existing.MoveTo(index);
            }
        }
    }

    public bool Contains(Guid personId) => _people.Any(p => p.PersonId == personId);

    /// <summary>Člověk se sám zapíše na volné místo.</summary>
    public void SignUp(Guid personId)
    {
        if (Contains(personId))
        {
            return;
        }

        if (_people.Count >= MaxPeople)
        {
            throw new DomainException(L.T("Buňka je plná.", "The cell is full."));
        }

        _people.Add(ScheduleEntryPerson.Create(Id, personId, _people.Count == 0 ? 0 : _people.Max(p => p.SortOrder) + 1));
    }

    public void Withdraw(Guid personId) => _people.RemoveAll(p => p.PersonId == personId);

    /// <summary>„Nemůžu“ – člověk zůstává v rozpisu, ale buňka svítí, že je potřeba náhrada.</summary>
    public void SetDeclined(Guid personId, bool declined, DateTimeOffset now)
    {
        var person = _people.FirstOrDefault(p => p.PersonId == personId)
            ?? throw new DomainException(L.T("V této službě nejsi zapsaný.", "You are not on this duty."));
        person.SetDeclined(declined, now);
    }
}

/// <summary>Člověk v buňce rozpisu (s pořadím a případným „nemůžu“).</summary>
public sealed class ScheduleEntryPerson : IOrganizationScoped
{
    private ScheduleEntryPerson()
    {
    }

    public Guid OrganizationId { get; private set; }

    public Guid EntryId { get; private set; }

    public Guid PersonId { get; private set; }

    public Person Person { get; private set; } = null!;

    public int SortOrder { get; private set; }

    public DateTimeOffset? DeclinedAt { get; private set; }

    internal static ScheduleEntryPerson Create(Guid entryId, Guid personId, int sortOrder) =>
        new() { EntryId = entryId, PersonId = personId, SortOrder = sortOrder };

    internal void MoveTo(int sortOrder) => SortOrder = sortOrder;

    internal void SetDeclined(bool declined, DateTimeOffset now) => DeclinedAt = declined ? DeclinedAt ?? now : null;
}
