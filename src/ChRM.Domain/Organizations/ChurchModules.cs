namespace ChRM.Domain.Organizations;

/// <summary>
/// Moduly kostela – admin si zapne jen to, co sbor opravdu používá. Vypnutý modul není v menu
/// a jeho oprávnění nikdo nemá (data i logika zůstávají, jen nejsou „k dostání“).
/// </summary>
public static class ChurchModules
{
    /// <summary>Rozpis nedělních služeb (tabulka zodpovědností).</summary>
    public const string Schedule = "schedule";

    /// <summary>Písně – seznam, co se kdy zpívalo, statistiky.</summary>
    public const string Songs = "songs";

    /// <summary>Kapely a jejich vedoucí.</summary>
    public const string Bands = "bands";

    /// <summary>Seznam lidí pro členy (admin lidi spravuje vždy).</summary>
    public const string People = "people";

    /// <summary>Skupinky a docházka.</summary>
    public const string Groups = "groups";

    /// <summary>Zápisky ze staršovstva.</summary>
    public const string Elders = "elders";

    public static IReadOnlyList<string> All { get; } = [Schedule, Songs, Bands, People, Groups, Elders];

    /// <summary>Nový kostel začíná jednoduše: rozpis, písně a kapely. Další moduly zapne admin.</summary>
    public static IReadOnlyList<string> Default { get; } = [Schedule, Songs, Bands];

    public static bool IsKnown(string module) => All.Contains(module, StringComparer.Ordinal);

    /// <summary>Jen známé moduly, bez duplicit, v pevném pořadí.</summary>
    public static List<string> Normalize(IEnumerable<string> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        var set = modules.ToHashSet(StringComparer.Ordinal);
        return [.. All.Where(set.Contains)];
    }
}
