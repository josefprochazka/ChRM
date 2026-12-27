using ChRM.Domain.Common;

namespace ChRM.Domain.Bands;

/// <summary>Kapela v pořadí střídání. Název je uložený i tady, ať proběhlé neděle zůstanou čitelné, když kapela skončí.</summary>
public sealed record BandSlot(Guid BandId, string Name);

/// <summary>
/// Střídání kapel: od které neděle a v jakém pořadí se opakují dokola. Neděle se nikam nevyplňují, počítají se (<see cref="BandPlan"/>).
/// Nové střídání platí od svého začátku, dřívější neděle řídí to předchozí. Bez kapel = od té neděle se nestřídá.
/// </summary>
public sealed class BandRotation : OrganizationScopedEntity
{
    public const int MaxBands = 20;

    private BandRotation()
    {
    }

    public DateOnly StartsOn { get; private set; }

    public IReadOnlyList<BandSlot> Slots { get; private set; } = [];

    public static BandRotation Create(DateOnly startsOn, IReadOnlyList<BandSlot> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        if (startsOn.DayOfWeek != DayOfWeek.Sunday)
        {
            throw new DomainException(L.T("Střídání začíná vždy nedělí.", "The rotation always starts on a Sunday."));
        }

        if (slots.Count > MaxBands || slots.DistinctBy(s => s.BandId).Count() != slots.Count)
        {
            throw new DomainException(L.T("Každá kapela může být ve střídání jen jednou.", "Each band can be in the rotation only once."));
        }

        return new BandRotation { StartsOn = startsOn, Slots = [.. slots] };
    }
}

/// <summary>Výjimka ze střídání: tuhle neděli hraje jiná kapela (vzniká prohozením dvou nedělí).</summary>
public sealed class BandRotationChange : OrganizationScopedEntity
{
    private BandRotationChange()
    {
    }

    public DateOnly Date { get; private set; }

    public Guid BandId { get; private set; }

    public string BandName { get; private set; } = null!;

    public static BandRotationChange Create(DateOnly date, BandSlot band)
    {
        var change = new BandRotationChange { Date = date };
        change.Set(band);
        return change;
    }

    public void Set(BandSlot band)
    {
        ArgumentNullException.ThrowIfNull(band);
        BandId = band.BandId;
        BandName = band.Name;
    }
}

/// <summary>Která kapela má kterou neděli: střídání + prohozené neděle.</summary>
public sealed class BandPlan(IEnumerable<BandRotation> rotations, IEnumerable<BandRotationChange> changes)
{
    private readonly List<BandRotation> _rotations = [.. rotations.OrderByDescending(r => r.StartsOn).ThenByDescending(r => r.Id)];
    private readonly Dictionary<DateOnly, BandSlot> _changes = changes.ToDictionary(c => c.Date, c => new BandSlot(c.BandId, c.BandName));

    /// <summary>Poslední nastavené střídání (může začínat i v budoucnu).</summary>
    public BandRotation? Latest => _rotations.FirstOrDefault();

    public BandSlot? On(DateOnly date) => _changes.GetValueOrDefault(date) ?? Regular(date);

    /// <summary>Neděle v období, na které vychází nějaká kapela.</summary>
    public IEnumerable<(DateOnly Date, BandSlot Band)> Between(DateOnly from, DateOnly to)
    {
        for (var date = from.AddDays((7 - (int)from.DayOfWeek) % 7); date <= to; date = date.AddDays(7))
        {
            if (On(date) is { } band)
            {
                yield return (date, band);
            }
        }
    }

    /// <summary>Kapela podle pořadí, bez prohození.</summary>
    public BandSlot? Regular(DateOnly date)
    {
        if (date.DayOfWeek != DayOfWeek.Sunday || _rotations.Find(r => r.StartsOn <= date) is not { Slots.Count: > 0 } rotation)
        {
            return null;
        }

        return rotation.Slots[(date.DayNumber - rotation.StartsOn.DayNumber) / 7 % rotation.Slots.Count];
    }
}
