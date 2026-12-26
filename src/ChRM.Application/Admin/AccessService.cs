using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.Domain.People;
using FluentValidation;

namespace ChRM.Application.Admin;

public interface IAccessService
{
    Task<IReadOnlyList<AdminUserDto>> ListUsersAsync(CancellationToken cancellationToken);

    Task<PermissionOverviewDto> GetOverviewAsync(CancellationToken cancellationToken);

    /// <summary>Změní, co role v kostele smí. Platí hned všem, kdo ji mají.</summary>
    Task<PermissionOverviewDto> SetRolePermissionsAsync(string role, SetRolePermissionsRequest request, CancellationToken cancellationToken);

    Task<GrantAccessResultDto> GrantAccessAsync(Guid personId, GrantAccessRequest request, CancellationToken cancellationToken);

    Task RevokeAccessAsync(Guid personId, CancellationToken cancellationToken);

    Task ResendInvitationAsync(Guid personId, CancellationToken cancellationToken);

    Task SetRolesAsync(Guid personId, SetRolesRequest request, CancellationToken cancellationToken);

    Task<PagedResult<AuditEntryDto>> ListAuditAsync(int page, int pageSize, CancellationToken cancellationToken);
}

/// <summary>
/// Správa přístupů a rolí v kostele (jen admin). Každá změna jde do auditního záznamu.
/// Oprávnění se počítají při každém požadavku z databáze, takže odebrání platí okamžitě.
/// </summary>
internal sealed class AccessService(
    IPersonRepository people,
    IOrganizationRepository organizations,
    IAccountService accounts,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<SetRolesRequest> setRolesValidator) : IAccessService
{
    public async Task<IReadOnlyList<AdminUserDto>> ListUsersAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);

        var rows = await people.ListForAdminAsync(cancellationToken);
        var customPermissions = (await organizations.GetCurrentAsync(cancellationToken)).CustomRolePermissions;
        var accountsByPerson = await accounts.GetAccountsAsync(cancellationToken);

        return [.. rows.Select(row =>
        {
            accountsByPerson.TryGetValue(row.PersonId, out var account);
            var roles = row.HasAccess ? row.Roles : [];
            var serviceCodes = row.Services.Select(s => s.Code).ToHashSet(StringComparer.Ordinal);
            var isAdmin = roles.Contains(Roles.Admin);
            IReadOnlyList<string> effectiveRoles = row.HasAccess && row.Services.Count > 0 ? [.. roles, Roles.Serving] : roles;

            return new AdminUserDto(
                row.PersonId,
                row.FirstName,
                row.LastName,
                row.Email,
                row.MembershipStatus,
                row.HasAccess,
                row.HasAccount,
                row.IsArchived,
                row.Services,
                roles,
                account is null ? null : new AccountStatusDto(account.HasPassword, account.HasGoogleLogin, account.EmailConfirmed, account.IsLockedOut),
                [.. RolePermissions.Effective(effectiveRoles, currentUser.Modules, customPermissions).Order(StringComparer.Ordinal)],
                [.. ServiceSections.RequiredServiceCodes
                    .Where(section => row.HasAccess && (isAdmin || serviceCodes.Contains(section.Value)))
                    .Select(section => section.Key)]);
        })];
    }

    public async Task<PermissionOverviewDto> GetOverviewAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);

        var custom = (await organizations.GetCurrentAsync(cancellationToken)).CustomRolePermissions;
        var permissions = Permissions.All
            .Select(p =>
            {
                var requires = PermissionRules.RequiredFor(p);
                return new PermissionDto(
                    p,
                    Permissions.Describe(p),
                    ModulePermissions.ModuleFor(p),
                    !PermissionRules.CanGrant(p),
                    requires,
                    [.. requires.Append(p).Select(ModulePermissions.ModuleFor).OfType<string>().Distinct().Except(currentUser.Modules)]);
            })
            .ToList();
        var roles = Roles.Configurable.Append(Roles.Admin)
            .Select(role => new RolePermissionsDto(
                role,
                role != Roles.Admin,
                custom?.ContainsKey(role) == true,
                [.. Permissions.All.Where(RolePermissions.ForRole(role, custom).Contains)]))
            .ToList();
        var sections = ServiceSections.RequiredServiceCodes.Select(s => new ServiceSectionDto(s.Key, s.Value)).ToList();

        return new PermissionOverviewDto(permissions, roles, sections, await people.CountActiveAdminsAsync(cancellationToken));
    }

    public async Task<PermissionOverviewDto> SetRolePermissionsAsync(string role, SetRolePermissionsRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        ArgumentNullException.ThrowIfNull(request);
        if (request.Permissions?.FirstOrDefault(p => !PermissionRules.CanGrant(p)) is { } forbidden)
        {
            throw new DomainException(L.T(
                $"Tohle oprávnění může mít jen správce: {Permissions.Describe(forbidden)}",
                $"Only an admin can have this permission: {Permissions.Describe(forbidden)}"));
        }

        var church = await organizations.GetCurrentAsync(cancellationToken);
        var before = RolePermissions.ForRole(role, church.CustomRolePermissions);
        var desired = request.Permissions is null ? null : PermissionRules.Complete(request.Permissions);
        church.SetRolePermissions(role, desired is null || RolePermissions.ForRole(role).SetEquals(desired) ? null : desired);

        var after = RolePermissions.ForRole(role, church.CustomRolePermissions);
        var changes = after.Except(before).Select(p => $"+{p}").Concat(before.Except(after).Select(p => $"-{p}")).ToList();
        if (changes.Count > 0)
        {
            auditLog.Add(AuditLogEntry.Create(
                AuditAction.RolePermissionsChanged, currentUser.PersonId, null, $"{role}: {string.Join(", ", changes)}", clock.Now));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetOverviewAsync(cancellationToken);
    }

    public async Task<GrantAccessResultDto> GrantAccessAsync(Guid personId, GrantAccessRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        var person = await LoadAsync(personId, cancellationToken);

        var linked = false;
        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            person.GrantAccess(clock.Now);
            auditLog.Add(AuditLogEntry.Create(AuditAction.AccessGranted, currentUser.PersonId, personId, null, clock.Now));
            await unitOfWork.SaveChangesAsync(ct);

            // Má už člověk účet s ověřeným e-mailem? Pak kostel uvidí hned, bez čekání na pozvánku.
            linked = await accounts.TryLinkExistingAccountAsync(person, ct);
            if (linked)
            {
                auditLog.Add(AuditLogEntry.Create(AuditAction.AccountLinked, currentUser.PersonId, personId, null, clock.Now));
                await unitOfWork.SaveChangesAsync(ct);
            }
        }, cancellationToken);

        var invitationSent = false;
        if (request.SendInvitation && person.Email is not null)
        {
            await SendInvitationAsync(person, cancellationToken);
            invitationSent = true;
        }

        return new GrantAccessResultDto(linked, invitationSent);
    }

    public async Task RevokeAccessAsync(Guid personId, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        var person = await LoadAsync(personId, cancellationToken);
        if (!person.HasAccess)
        {
            return;
        }

        await LastAdminGuard.EnsureNotLastAdminAsync(people, person, cancellationToken);

        person.RevokeAccess(clock.Now);
        auditLog.Add(AuditLogEntry.Create(AuditAction.AccessRevoked, currentUser.PersonId, personId, null, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ResendInvitationAsync(Guid personId, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        var person = await LoadAsync(personId, cancellationToken);
        if (!person.HasAccess || person.Email is null)
        {
            throw new DomainException(L.T(
                "Pozvánku lze poslat jen člověku s přístupem a e-mailem.",
                "An invitation can only be sent to a person with access and an e-mail."));
        }

        await SendInvitationAsync(person, cancellationToken);
    }

    public async Task SetRolesAsync(Guid personId, SetRolesRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        await setRolesValidator.ValidateAndThrowAsync(request, cancellationToken);

        var person = await LoadAsync(personId, cancellationToken);
        var before = person.Roles.ToList();

        if (person.HasRole(Roles.Admin) && !request.Roles.Contains(Roles.Admin))
        {
            await LastAdminGuard.EnsureNotLastAdminAsync(people, person, cancellationToken);
        }

        person.SetRoles(request.Roles, clock.Now);

        foreach (var role in person.Roles.Except(before))
        {
            auditLog.Add(AuditLogEntry.Create(AuditAction.RoleAdded, currentUser.PersonId, personId, role, clock.Now));
        }

        foreach (var role in before.Except(person.Roles))
        {
            auditLog.Add(AuditLogEntry.Create(AuditAction.RoleRemoved, currentUser.PersonId, personId, role, clock.Now));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public Task<PagedResult<AuditEntryDto>> ListAuditAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AuditRead);
        return auditLog.ListAsync(Math.Max(page, 1), Math.Clamp(pageSize, 1, 200), cancellationToken);
    }

    private async Task SendInvitationAsync(Person person, CancellationToken cancellationToken)
    {
        await accounts.SendChurchInvitationAsync(person, cancellationToken);
        auditLog.Add(AuditLogEntry.Create(AuditAction.InvitationSent, currentUser.PersonId, person.Id, null, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<Person> LoadAsync(Guid personId, CancellationToken cancellationToken) =>
        await people.GetAsync(personId, cancellationToken) ?? throw new NotFoundException(L.T("Člověk", "Person"), personId);
}
