using ChRM.Domain.Common;

namespace ChRM.Domain.Schedule;

public enum ScheduleColumnKind
{
    /// <summary>Buňka obsahuje lidi (kdo slouží), případně poznámku.</summary>
    People = 0,

    /// <summary>Buňka je volný text (písně, biblický příběh…).</summary>
    Text = 1,
}

/// <summary>Které písně dne sloupec ukazuje. Berou se ze zápisu písní (SongPlay), v rozpisu se nepíšou podruhé.</summary>
public enum ScheduleSongSlot
{
    First = 1,

    Second = 2,

    /// <summary>Třetí a další – „Písně po kázání“.</summary>
    Rest = 3,
}

public static class ScheduleSongSlots
{
    /// <summary>Do kterého sloupce patří píseň podle pořadí (1, 2, 3 a dál).</summary>
    public static ScheduleSongSlot Of(int position) => position switch
    {
        1 => ScheduleSongSlot.First,
        2 => ScheduleSongSlot.Second,
        _ => ScheduleSongSlot.Rest,
    };
}

/// <summary>
/// Sloupec rozpisu služeb („Kázání“, „Vedoucí kapely“, „Písně po kázání“…). Každý kostel si je nastaví sám,
/// výchozí sada odpovídá původnímu Google Sheetu. Navázaná služba (číselník) určuje, koho nabízet a kdo se smí sám přihlásit.
/// </summary>
public sealed class ScheduleColumn : OrganizationScopedEntity
{
    public const int NameMaxLength = 100;
    public const int HintMaxLength = 200;

    /// <summary>Barvy jako v sheetu – klíče, které umí frontend vykreslit.</summary>
    public static IReadOnlyList<string> Colors { get; } =
        ["rose", "orange", "amber", "lime", "emerald", "teal", "sky", "indigo", "violet", "pink", "slate"];

    private ScheduleColumn()
    {
    }

    public string Name { get; private set; } = null!;

    /// <summary>Krátké vysvětlení pod názvem (např. „Kdo je Bůh?“ u první písně).</summary>
    public string? Hint { get; private set; }

    public string Color { get; private set; } = null!;

    public ScheduleColumnKind Kind { get; private set; }

    public int SortOrder { get; private set; }

    /// <summary>Štítek – do buňky se nabízejí jen lidé, kteří ho mají. Bez štítku se nabízejí všichni.</summary>
    public Guid? ServiceTypeId { get; private set; }

    /// <summary>Druhý štítek (Kázání: Starší nebo Vikář, Hlídač a chůva).</summary>
    public Guid? SecondServiceTypeId { get; private set; }

    /// <summary>V editoru buňky je i „přidat někoho jiného“ – výběr z kohokoli.</summary>
    public bool AllowOthers { get; private set; }

    /// <summary>Lidé s navázanou službou se můžou na volné místo zapsat sami.</summary>
    public bool AllowSelfSignup { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Sloupec s písněmi: plní se sám ze zápisu písní. Určí se podle názvu při založení, přejmenování ho nemění.</summary>
    public ScheduleSongSlot? SongSlot { get; private set; }

    /// <summary>Patří sem člověk s těmito štítky? Sloupec bez štítku je pro všechny.</summary>
    public bool IsFor(IEnumerable<Guid> serviceTypeIds) =>
        ServiceTypeId is null || serviceTypeIds.Any(id => id == ServiceTypeId || id == SecondServiceTypeId);

    public static ScheduleColumn Create(
        string name,
        string? hint,
        string color,
        ScheduleColumnKind kind,
        int sortOrder,
        Guid? serviceTypeId,
        bool allowSelfSignup,
        Guid? secondServiceTypeId = null,
        bool allowOthers = false)
    {
        var column = new ScheduleColumn { IsActive = true, SortOrder = sortOrder };
        column.Update(name, hint, color, kind, serviceTypeId, allowSelfSignup, secondServiceTypeId, allowOthers);
        column.SongSlot = kind == ScheduleColumnKind.Text ? SongSlotFor(column.Name) : null;
        return column;
    }

    private static ScheduleSongSlot? SongSlotFor(string name) => name.ToUpperInvariant() switch
    {
        "PRVNÍ PÍSEŇ" or "FIRST SONG" => ScheduleSongSlot.First,
        "DRUHÁ PÍSEŇ" or "SECOND SONG" => ScheduleSongSlot.Second,
        "PÍSNĚ PO KÁZÁNÍ" or "SONGS AFTER SERMON" => ScheduleSongSlot.Rest,
        _ => null,
    };

    public void Update(
        string name, string? hint, string color, ScheduleColumnKind kind, Guid? serviceTypeId, bool allowSelfSignup, Guid? secondServiceTypeId, bool allowOthers)
    {
        Name = Guard.Required(name, NameMaxLength, L.T("Název sloupce", "Column name"));
        Hint = Guard.Optional(hint, HintMaxLength, L.T("Popisek", "Hint"));
        Color = Colors.Contains(color, StringComparer.Ordinal)
            ? color
            : throw new DomainException(L.T("Neznámá barva.", "Unknown colour."));
        Kind = Enum.IsDefined(kind) ? kind : throw new DomainException(L.T("Neznámý typ sloupce.", "Unknown column type."));
        ServiceTypeId = serviceTypeId ?? secondServiceTypeId;
        SecondServiceTypeId = secondServiceTypeId == ServiceTypeId ? null : secondServiceTypeId;
        AllowOthers = allowOthers && ServiceTypeId is not null;
        AllowSelfSignup = allowSelfSignup && kind == ScheduleColumnKind.People;
    }

    public void MoveTo(int sortOrder) => SortOrder = sortOrder;

    public void SetActive(bool isActive) => IsActive = isActive;
}
