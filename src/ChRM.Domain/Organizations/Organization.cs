using ChRM.Domain.Common;

namespace ChRM.Domain.Organizations;

/// <summary>Společenství (tenant). Všechna data mají OrganizationId.</summary>
public sealed class Organization : Entity
{
    public const int NameMaxLength = 200;

    private Organization()
    {
    }

    public string Name { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public static Organization Create(string name, DateTimeOffset now) =>
        new() { Name = Guard.Required(name, NameMaxLength, "Název společenství"), CreatedAt = now };
}
