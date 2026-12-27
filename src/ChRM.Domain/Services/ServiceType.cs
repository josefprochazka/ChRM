using System.Text.RegularExpressions;
using ChRM.Domain.Common;
using ChRM.Domain.Schedule;

namespace ChRM.Domain.Services;

/// <summary>
/// Číselník služeb a vedení (vyznavač, vítač, hudebník, starší, vedoucí kapely…). <see cref="Code"/> je stabilní klíč,
/// na který se odkazují oprávnění (např. sekce jen pro službu "hudebnik").
/// </summary>
public sealed partial class ServiceType : OrganizationScopedEntity
{
    public const int CodeMaxLength = 50;
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;

    private ServiceType()
    {
    }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public bool IsActive { get; private set; }

    public ServiceKind Kind { get; private set; }

    /// <summary>Přidáním sem člověk získá roli, a tím i práva – smí to jen správce přístupů.</summary>
    public bool IsGuardedRole => Kind == ServiceKind.Role || Code is WellKnownServices.BandLeader or WellKnownServices.Elder or WellKnownServices.Vicar;

    /// <summary>Barva štítku – stejné klíče jako sloupce rozpisu.</summary>
    public string Color { get; private set; } = null!;

    public static ServiceType Create(
        string code, string name, string? description, ServiceKind kind = ServiceKind.Service, string color = "indigo")
    {
        var serviceType = new ServiceType { Code = NormalizeCode(code), IsActive = true };
        serviceType.Kind = Enum.IsDefined(kind) ? kind : throw new DomainException(L.T("Neplatný druh.", "Invalid kind."));
        serviceType.Update(name, description, color);
        return serviceType;
    }

    public static bool IsValidCode(string code) => CodePattern().IsMatch(code) && code.Length <= CodeMaxLength;

    public static string NormalizeCode(string? code)
    {
        var normalized = code?.Trim().ToLowerInvariant() ?? string.Empty;
        return IsValidCode(normalized)
            ? normalized
            : throw new DomainException(L.T("Kód služby smí obsahovat jen malá písmena bez diakritiky, číslice a pomlčky.", "The service code may only contain lowercase letters without diacritics, digits and dashes."));
    }

    public void Update(string name, string? description, string color)
    {
        Name = Guard.Required(name, NameMaxLength, L.T("Název služby", "Service name"));
        Description = Guard.Optional(description, DescriptionMaxLength, L.T("Popis", "Description"));
        Color = ScheduleColumn.Colors.Contains(color, StringComparer.Ordinal)
            ? color
            : throw new DomainException(L.T("Neznámá barva.", "Unknown color."));
    }

    public void SetActive(bool isActive)
    {
        if (!isActive && WellKnownServices.GivingRole.Contains(Code, StringComparer.Ordinal))
        {
            throw new DomainException(L.T($"„{Name}“ je zároveň role, proto nejde vypnout.", $"“{Name}” is also a role, so it cannot be deactivated."));
        }

        IsActive = isActive;
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex CodePattern();
}
