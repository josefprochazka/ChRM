namespace ChRM.Domain.Access;

/// <summary>
/// Role v kostele – platí vždy jen pro jeden kostel (člověk může být adminem v jednom a členem v jiném).
/// Služby (hudebník, vítač…) nejsou role, ale štítky. Kdo má přístup bez role a bez služby,
/// zatím nevidí nic („čeká na přiřazení“) – role přiděluje jen admin konkrétním lidem.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Leader = "Vedouci";
    public const string Elder = "Starsi";
    public const string Member = "Clen";

    /// <summary>Hudebník – vidí a upravuje písně, vidí kapely a jejich vedoucí, rozpis.</summary>
    public const string Musician = "Hudebnik";

    /// <summary>
    /// Odvozená role (nepřiděluje se): člověk má aspoň jednu službu (hudebník, vítač…), takže vidí rozpis.
    /// Doplňuje se do claimů při každém požadavku, v databázi uložená není.
    /// </summary>
    public const string Serving = "Sluzba";

    /// <summary>Odvozená role (nepřiděluje se): vede aspoň jednu kapelu, takže smí zapisovat písně.</summary>
    public const string BandLeader = "VedouciKapely";

    public static IReadOnlyList<string> All { get; } = [Admin, Leader, Elder, Musician, Member];

    /// <summary>Role (i odvozené), u kterých si kostel sám nastaví, co smí. Správce smí vždy všechno.</summary>
    public static IReadOnlyList<string> Configurable { get; } = [Member, Serving, Musician, BandLeader, Elder, Leader];

    public static bool IsKnown(string role) => All.Contains(role, StringComparer.Ordinal);
}

/// <summary>Role celé platformy (mimo kostely). Správce platformy vidí seznam kostelů, ale ne jejich data.</summary>
public static class PlatformRoles
{
    public const string Admin = "PlatformAdmin";
}
