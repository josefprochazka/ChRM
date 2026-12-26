using ChRM.Application.People;
using ChRM.Domain.Audit;
using ChRM.Domain.People;
using ChRM.Domain.Services;
using FluentValidation;

namespace ChRM.Application.Admin;

public sealed record AdminPersonRow(
    Guid PersonId,
    string FirstName,
    string LastName,
    string? Email,
    MembershipStatus MembershipStatus,
    bool HasAccess,
    bool HasAccount,
    IReadOnlyList<string> Roles,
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
    bool HasAccount,
    bool IsArchived,
    IReadOnlyList<ServiceTagDto> Services,
    IReadOnlyList<string> Roles,
    AccountStatusDto? Account,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> Sections);

public sealed record AccountStatusDto(bool HasPassword, bool HasGoogleLogin, bool EmailConfirmed, bool IsLockedOut);

/// <summary>
/// Oprávnění pro obrazovku „Co kdo smí“. AdminOnly = nejde přidělit jiné roli, Requires = co se zapne spolu s ním,
/// MissingModules = moduly, které je potřeba zapnout, aby fungovalo.
/// </summary>
public sealed record PermissionDto(
    string Key, string Description, string? Module, bool AdminOnly, IReadOnlyList<string> Requires, IReadOnlyList<string> MissingModules);

/// <summary>Práva role. Name = název vlastní role (vestavěné si překládá web). IsCustom = kostel si je změnil oproti výchozím.</summary>
public sealed record RolePermissionsDto(string Role, string? Name, bool IsEditable, bool IsCustom, IReadOnlyList<string> Permissions);

/// <summary>Nová práva role; null = vrátit výchozí.</summary>
public sealed record SetRolePermissionsRequest(IReadOnlyList<string>? Permissions);

public sealed record PermissionOverviewDto(
    IReadOnlyList<PermissionDto> Permissions,
    IReadOnlyList<RolePermissionsDto> Roles,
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

/// <summary>Výsledek udělení přístupu – jestli se rovnou propojil existující účet a jestli odešla pozvánka.</summary>
public sealed record GrantAccessResultDto(bool AccountLinked, bool InvitationSent);

internal sealed class SetRolesRequestValidator : AbstractValidator<SetRolesRequest>
{
    public SetRolesRequestValidator()
    {
        RuleFor(x => x.Roles).NotNull();
        RuleForEach(x => x.Roles)
            .Must(role => Domain.Access.Roles.IsAssignable(role) || ServiceType.IsValidCode(role))
            .WithMessage(_ => L.T(
                $"Neznámá role. Povolené: {string.Join(", ", Domain.Access.Roles.Assignable)}.",
                $"Unknown role. Allowed: {string.Join(", ", Domain.Access.Roles.Assignable)}."));
    }
}
