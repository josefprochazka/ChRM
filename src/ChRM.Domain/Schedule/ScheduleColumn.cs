using ChRM.Domain.Common;

namespace ChRM.Domain.Schedule;

public enum ScheduleColumnKind
{
    /// <summary>Buňka obsahuje lidi (kdo slouží), případně poznámku.</summary>
    People = 0,

    /// <summary>Buňka je volný text (písně, biblický příběh…).</summary>
    Text = 1,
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

    /// <summary>Služba z číselníku – lidé s ní se nabízejí jako první.</summary>
    public Guid? ServiceTypeId { get; private set; }

    /// <summary>Lidé s navázanou službou se můžou na volné místo zapsat sami.</summary>
    public bool AllowSelfSignup { get; private set; }

    public bool IsActive { get; private set; }

    public static ScheduleColumn Create(
        string name,
        string? hint,
        string color,
        ScheduleColumnKind kind,
        int sortOrder,
        Guid? serviceTypeId,
        bool allowSelfSignup)
    {
        var column = new ScheduleColumn { IsActive = true, SortOrder = sortOrder };
        column.Update(name, hint, color, kind, serviceTypeId, allowSelfSignup);
        return column;
    }

    public void Update(string name, string? hint, string color, ScheduleColumnKind kind, Guid? serviceTypeId, bool allowSelfSignup)
    {
        Name = Guard.Required(name, NameMaxLength, L.T("Název sloupce", "Column name"));
        Hint = Guard.Optional(hint, HintMaxLength, L.T("Popisek", "Hint"));
        Color = Colors.Contains(color, StringComparer.Ordinal)
            ? color
            : throw new DomainException(L.T("Neznámá barva.", "Unknown colour."));
        Kind = Enum.IsDefined(kind) ? kind : throw new DomainException(L.T("Neznámý typ sloupce.", "Unknown column type."));
        ServiceTypeId = serviceTypeId;
        AllowSelfSignup = allowSelfSignup && kind == ScheduleColumnKind.People;
    }

    public void MoveTo(int sortOrder) => SortOrder = sortOrder;

    public void SetActive(bool isActive) => IsActive = isActive;
}
