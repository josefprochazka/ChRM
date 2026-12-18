using System.Text.RegularExpressions;
using ChRM.Domain.Common;

namespace ChRM.Domain.Services;

/// <summary>
/// Číselník služeb (kazatel, vítač, káva, hudebník…). <see cref="Code"/> je stabilní klíč,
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

    public static ServiceType Create(string code, string name, string? description)
    {
        var serviceType = new ServiceType { Code = NormalizeCode(code), IsActive = true };
        serviceType.Update(name, description);
        return serviceType;
    }

    public static string NormalizeCode(string? code)
    {
        var normalized = code?.Trim().ToLowerInvariant() ?? string.Empty;
        return CodePattern().IsMatch(normalized) && normalized.Length <= CodeMaxLength
            ? normalized
            : throw new DomainException(L.T("Kód služby smí obsahovat jen malá písmena bez diakritiky, číslice a pomlčky.", "The service code may only contain lowercase letters without diacritics, digits and dashes."));
    }

    public void Update(string name, string? description)
    {
        Name = Guard.Required(name, NameMaxLength, L.T("Název služby", "Service name"));
        Description = Guard.Optional(description, DescriptionMaxLength, L.T("Popis", "Description"));
    }

    public void SetActive(bool isActive) => IsActive = isActive;

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex CodePattern();
}
