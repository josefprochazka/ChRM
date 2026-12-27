namespace ChRM.Domain.Services;

public enum ServiceKind
{
    /// <summary>Služba (vítač, zvukař…). Kdo nějakou má, je služebník.</summary>
    Service = 0,

    /// <summary>Vedení (starší, vedoucí skupinky…) – označení, podle kterého se lidé hledají. Některá jsou zároveň role (<see cref="WellKnownServices.GivingRole"/>).</summary>
    Leadership = 1,

    /// <summary>Vlastní role, kterou si kostel přidal – kdo v ní je, má práva nastavená v „Co kdo smí“.</summary>
    Role = 2,
}

/// <summary>Kódy, na které se odkazuje aplikace. Názvy si kostel může změnit, kód zůstává.</summary>
public static class WellKnownServices
{
    public const string Musician = "hudebnik";
    public const string Elder = "starsi";
    public const string Vicar = "vikar";
    public const string BandLeader = "vedouci-kapely";
    public const string GroupLeader = "vedouci-skupinky";
    public const string ServiceLeader = "vedouci-sluzby";

    /// <summary>Plynou z nich role, proto nejdou vypnout.</summary>
    public static IReadOnlyList<string> GivingRole { get; } = [Musician, BandLeader, Elder, Vicar];
}
