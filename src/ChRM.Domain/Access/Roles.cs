namespace ChRM.Domain.Access;

/// <summary>
/// Role určují, jaké UI a funkce uživatel dostane. Služby (hudebník, vítač…) nejsou role, ale štítky.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Leader = "Vedouci";
    public const string Member = "Clen";

    public static IReadOnlyList<string> All { get; } = [Admin, Leader, Member];

    public static bool IsKnown(string role) => All.Contains(role, StringComparer.Ordinal);
}
