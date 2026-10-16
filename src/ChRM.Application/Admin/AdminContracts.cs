using ChRM.Application.People;
using ChRM.Domain.Audit;
using ChRM.Domain.People;
using FluentValidation;

namespace ChRM.Application.Admin;

public sealed record AdminPersonRow(
    Guid PersonId,
    string FirstName,
    string LastName,
    string? Email,
    MembershipStatus MembershipStatus,
    bool HasAccess,
    bool IsArchived,
    IReadOnlyList<ServiceTagDto> Services);

/// <summary>Řádek admin obrazovky: člověk, přístup, role, služby a co z toho plyne, že vidí.</summary>
public sealed record AdminUserDto(
    Guid PersonId,
    string FirstName,
    string LastName,
    string? Email,
    MembershipStatus MembershipStatus,
    bool HasAccess,
    bool IsArchived,
    IReadOnlyList<ServiceTagDto> Services,
    IReadOnlyList<string> Roles,
    AccountStatusDto? Account,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> Sections);

public sealed record AccountStatusDto(bool HasPassword, bool HasGoogleLogin, bool EmailConfirmed, bool IsLockedOut);

public sealed record PermissionDto(string Key, string Description);

public sealed record RolePermissionsDto(string Role, IReadOnlyList<PermissionDto> Permissions);

public sealed record ServiceSectionDto(string Section, string ServiceCode);

public sealed record PermissionOverviewDto(
    IReadOnlyList<RolePermissionsDto> Roles,
    IReadOnlyList<ServiceSectionDto> Sections,
    int ActiveAdminCount);

public sealed record AuditEntryDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    AuditAction Action,
    PersonRefDto? Actor,
    PersonRefDto? Target,
    string? Details);

public sealed record GrantAccessRequest(bool SendInvitation = true);

public sealed record SetRolesRequest(IReadOnlyList<string> Roles);

internal sealed class SetRolesRequestValidator : AbstractValidator<SetRolesRequest>
{
    public SetRolesRequestValidator()
    {
        RuleFor(x => x.Roles).NotNull();
        RuleForEach(x => x.Roles)
            .Must(Domain.Access.Roles.IsKnown)
            .WithMessage(role => $"Neznámá role. Povolené: {string.Join(", ", Domain.Access.Roles.All)}.");
    }
}
