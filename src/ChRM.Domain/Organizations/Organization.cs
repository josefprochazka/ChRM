using ChRM.Domain.Common;

namespace ChRM.Domain.Organizations;

/// <summary>
/// Kostel / sbor (tenant). Funguje jako soukromá skupina: založit ho smí kdokoli s účtem,
/// zakladatel se stane adminem a další lidé se dostanou dovnitř jen na pozvánku. Všechna data mají OrganizationId.
/// </summary>
public sealed class Organization : Entity
{
    public const int NameMaxLength = 200;
    public const int CityMaxLength = 100;
    public const int InviteCodeLength = 10;

    private Organization()
    {
    }

    public string Name { get; private set; } = null!;

    public string? City { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Účet, který kostel založil (jen informace pro správce platformy).</summary>
    public Guid? CreatedByUserId { get; private set; }

    /// <summary>Kód do pozvánkového odkazu (/join/kód). Kdo ho zná, může požádat o vstup – admin žádost schválí.</summary>
    public string InviteCode { get; private set; } = null!;

    /// <summary>Zablokováno správcem platformy (např. spam) – nikdo se do kostela nedostane, data zůstávají.</summary>
    public DateTimeOffset? BlockedAt { get; private set; }

    public bool IsBlocked => BlockedAt is not null;

    /// <summary>Zapnuté moduly (<see cref="ChurchModules"/>).</summary>
    public List<string> Modules { get; private set; } = [];

    /// <summary>Role, kterým kostel změnil práva: role → oprávnění. Role, která tu není, má výchozí práva.</summary>
    public Dictionary<string, List<string>>? CustomRolePermissions { get; private set; }

    public static Organization Create(string name, string? city, Guid? createdByUserId, DateTimeOffset now)
    {
        var organization = new Organization
        {
            CreatedAt = now,
            CreatedByUserId = createdByUserId,
            InviteCode = SecureCode.Create(InviteCodeLength),
            Modules = [.. ChurchModules.Default],
        };
        organization.Rename(name, city);
        return organization;
    }

    public void Rename(string name, string? city)
    {
        Name = Guard.Required(name, NameMaxLength, L.T("Název kostela", "Church name"));
        City = Guard.Optional(city, CityMaxLength, L.T("Město", "City"));
    }

    /// <summary>Nový pozvánkový odkaz – starý přestane platit (např. když unikl ven).</summary>
    public void RegenerateInviteCode() => InviteCode = SecureCode.Create(InviteCodeLength);

    public void SetModules(IEnumerable<string> modules)
    {
        var desired = modules.ToList();
        if (desired.FirstOrDefault(m => !ChurchModules.IsKnown(m)) is { } unknown)
        {
            throw new DomainException(L.T($"Neznámý modul: {unknown}", $"Unknown module: {unknown}"));
        }

        Modules = ChurchModules.Normalize(desired);
    }

    /// <summary>Nastaví, co role v kostele smí; null = vrátit výchozí práva.</summary>
    public void SetRolePermissions(string role, IReadOnlyList<string>? permissions, bool isChurchRole = false)
    {
        if (!isChurchRole && !Access.Roles.Configurable.Contains(role, StringComparer.Ordinal))
        {
            throw new DomainException(L.T("Práva této role se měnit nedají.", "This role's permissions cannot be changed."));
        }

        var custom = new Dictionary<string, List<string>>(CustomRolePermissions ?? [], StringComparer.Ordinal);
        custom.Remove(role);
        if (permissions is not null)
        {
            custom[role] = [.. permissions];
        }

        CustomRolePermissions = custom.Count == 0 ? null : custom;
    }

    public void Block(DateTimeOffset now) => BlockedAt ??= now;

    public void Unblock() => BlockedAt = null;
}
