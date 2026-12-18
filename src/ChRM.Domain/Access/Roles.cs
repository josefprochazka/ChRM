namespace ChRM.Domain.Access;

/// <summary>
/// Role v kostele – platí vždy jen pro jeden kostel (člověk může být adminem v jednom a členem v jiném).
/// Služby (hudebník, vítač…) nejsou role, ale štítky.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Leader = "Vedouci";
    public const string Member = "Clen";

    public static IReadOnlyList<string> All { get; } = [Admin, Leader, Member];

    public static bool IsKnown(string role) => All.Contains(role, StringComparer.Ordinal);
}

/// <summary>Role celé platformy (mimo kostely). Správce platformy vidí seznam kostelů, ale ne jejich data.</summary>
public static class PlatformRoles
{
    public const string Admin = "PlatformAdmin";
}
