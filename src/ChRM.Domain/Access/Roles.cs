using ChRM.Domain.Services;

namespace ChRM.Domain.Access;

/// <summary>
/// Role v kostele – platí vždy jen pro jeden kostel (člověk může být správcem v jednom a členem v jiném).
/// Práva dávají jen role. Vedoucí kapely, skupinky nebo služby není role, ale označení (<see cref="ServiceKind.Leadership"/>)
/// a žádná práva nepřidává.
/// U osoby se ukládá jen Správce a Člen; ostatní role plynou z toho, do čeho člověk patří – stejný údaj tak není na dvou místech.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Member = "Clen";

    /// <summary>Hudebník – patří do skupiny <see cref="WellKnownServices.Musician"/>.</summary>
    public const string Musician = "Hudebnik";

    /// <summary>Starší – patří do skupiny <see cref="WellKnownServices.Elder"/>.</summary>
    public const string Elder = "Starsi";

    /// <summary>Služebník (nepřiděluje se): má aspoň jednu službu (hudebník, vítač…).</summary>
    public const string Serving = "Sluzba";

    /// <summary>Nečlen (nepřiděluje se): má přístup, ale žádnou jinou roli.</summary>
    public const string NonMember = "Neclen";

    /// <summary>Role uložené přímo u osoby.</summary>
    public static IReadOnlyList<string> Stored { get; } = [Admin, Member];

    /// <summary>Role, které správce přiděluje.</summary>
    public static IReadOnlyList<string> Assignable { get; } = [Member, Musician, Elder, Admin];

    /// <summary>Role, u kterých si kostel sám nastaví, co smí. Správce smí vždy všechno.</summary>
    public static IReadOnlyList<string> Configurable { get; } = [NonMember, Member, Musician, Serving, Elder];

    public static bool IsAssignable(string role) => Assignable.Contains(role, StringComparer.Ordinal);

    /// <summary>Kód skupiny, ze které role plyne; null = role uložená u osoby.</summary>
    public static string? ServiceCodeOf(string role) => role switch
    {
        Musician => WellKnownServices.Musician,
        Elder => WellKnownServices.Elder,
        _ => null,
    };

    /// <summary>Všechny role člověka s přístupem: uložené + ty, které plynou ze služeb. Kdo nemá žádnou, je nečlen.</summary>
    public static IReadOnlyList<string> Of(IEnumerable<string> stored, IEnumerable<(string Code, ServiceKind Kind)> services)
    {
        var storedRoles = stored.ToList();
        var serviceList = services.ToList();
        var codes = serviceList.Select(s => s.Code).ToHashSet(StringComparer.Ordinal);

        List<string> roles = [.. Configurable.Append(Admin).Where(role =>
            Stored.Contains(role, StringComparer.Ordinal) ? storedRoles.Contains(role, StringComparer.Ordinal)
            : ServiceCodeOf(role) is { } code ? codes.Contains(code)
            : role == Serving && serviceList.Exists(s => s.Kind == ServiceKind.Service))];

        // Vlastní role kostela – klíčem je kód skupiny (malými písmeny, s vestavěnými se nepotká).
        roles.AddRange(serviceList.Where(s => s.Kind == ServiceKind.Role).Select(s => s.Code).Order(StringComparer.Ordinal));
        return roles.Count == 0 ? [NonMember] : roles;
    }
}

/// <summary>Role celé platformy (mimo kostely). Správce platformy vidí seznam kostelů, ale ne jejich data.</summary>
public static class PlatformRoles
{
    public const string Admin = "PlatformAdmin";
}
