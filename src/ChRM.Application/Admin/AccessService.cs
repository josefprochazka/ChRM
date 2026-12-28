using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.ServiceTypes;
using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.Domain.People;
using ChRM.Domain.Services;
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
    IServiceTypeRepository serviceTypes,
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
            IReadOnlyList<string> roles = row.HasAccess ? Roles.Of(row.Roles, row.Services.Select(s => (s.Code, s.Kind))) : [];
            var serviceCodes = row.Services.Select(s => s.Code).ToHashSet(StringComparer.Ordinal);
            var isAdmin = roles.Contains(Roles.Admin);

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
                [.. RolePermissions.Effective(roles, customPermissions).Order(StringComparer.Ordinal)],
                [.. ServiceSections.RequiredServiceCodes
                    .Where(section => row.HasAccess && (isAdmin || serviceCodes.Contains(section.Value)))
                    .Select(section => section.Key)],
                row.Nickname,
                row.LastSeenAt);
        })];
    }

    public async Task<PermissionOverviewDto> GetOverviewAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);

        var custom = (await organizations.GetCurrentAsync(cancellationToken)).CustomRolePermissions;
        var permissions = Permissions.All
            .Where(PermissionRules.CanGrant)
            .Select(p => new PermissionDto(p, Permissions.Describe(p), PermissionAreas.For(p), PermissionRules.RequiredFor(p), PermissionRules.OnlyFor(p)))
            .ToList();
        var roles = Roles.Configurable
            .Select(role => (Code: role, Name: (string?)null))
            .Concat((await ListChurchRolesAsync(cancellationToken)).Select(r => (r.Code, Name: (string?)r.Name)))
            .Select(role => new RolePermissionsDto(
                role.Code,
                role.Name,
                custom?.ContainsKey(role.Code) == true,
                [.. Permissions.All.Where(RolePermissions.ForRole(role.Code, custom).Contains)]))
            .ToList();

        return new PermissionOverviewDto(permissions, roles, await people.CountActiveAdminsAsync(cancellationToken));
    }

    public async Task<PermissionOverviewDto> SetRolePermissionsAsync(string role, SetRolePermissionsRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        ArgumentNullException.ThrowIfNull(request);
        if (request.Permissions?.FirstOrDefault(p => !PermissionRules.CanGrantTo(role, p)) is { } forbidden)
        {
            throw new DomainException(L.T(
                $"Téhle roli tohle oprávnění dát nejde: {Permissions.Describe(forbidden)}",
                $"This role cannot have this permission: {Permissions.Describe(forbidden)}"));
        }

        var church = await organizations.GetCurrentAsync(cancellationToken);
        var isChurchRole = (await ListChurchRolesAsync(cancellationToken)).Any(r => r.Code == role);
        var before = RolePermissions.ForRole(role, church.CustomRolePermissions);
        var desired = request.Permissions is null ? null : PermissionRules.Complete(request.Permissions);
        church.SetRolePermissions(role, desired is null || RolePermissions.ForRole(role).SetEquals(desired) ? null : desired, isChurchRole);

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
            if (request.Roles is { } roles)
            {
                await SetRolesAsync(personId, new SetRolesRequest(roles), ct);
            }

            if (request.Services is { } services)
            {
                await SetServicesAsync(person, services, ct);
            }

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

        person.SetRoles(request.Roles.Intersect(Roles.Stored), clock.Now);
        var added = person.Roles.Except(before).ToList();
        var removed = before.Except(person.Roles).ToList();

        // Hudebník, starší a vlastní role = členství ve skupině, ne další údaj u osoby.
        var churchRoles = (await ListChurchRolesAsync(cancellationToken)).Select(r => r.Code).ToList();
        if (request.Roles.FirstOrDefault(r => !Roles.IsAssignable(r) && !churchRoles.Contains(r, StringComparer.Ordinal)) is { } unknown)
        {
            throw new NotFoundException(L.T("Role", "Role"), unknown);
        }

        foreach (var role in Roles.Assignable.Where(r => Roles.ServiceCodeOf(r) is not null).Concat(churchRoles))
        {
            var service = await serviceTypes.GetByCodeAsync(Roles.ServiceCodeOf(role) ?? role, cancellationToken)
                ?? throw new NotFoundException(L.T("Služba", "Service"), role);
            // Vedoucí kapely je vždy i Hudebník.
            var wanted = request.Roles.Contains(role, StringComparer.Ordinal)
                || (role == Roles.Musician && request.Roles.Contains(Roles.BandLeader, StringComparer.Ordinal));
            if (wanted == person.HasService(service.Id))
            {
                continue;
            }

            if (wanted)
            {
                person.AssignService(service, clock.Today, currentUser.PersonId);
                added.Add(role);
            }
            else
            {
                person.RemoveService(service.Id);
                removed.Add(role);
            }
        }

        foreach (var role in added)
        {
            auditLog.Add(AuditLogEntry.Create(AuditAction.RoleAdded, currentUser.PersonId, personId, role, clock.Now));
        }

        foreach (var role in removed)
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

    /// <summary>Nastaví, v čem člověk slouží (štítky služeb kromě Hudebníka, ten je zároveň role).</summary>
    private async Task SetServicesAsync(Person person, IReadOnlyList<string> codes, CancellationToken cancellationToken)
    {
        var available = (await serviceTypes.ListAsync(includeInactive: false, cancellationToken))
            .Where(s => s.Kind == ServiceKind.Service && s.Code != WellKnownServices.Musician)
            .ToList();
        if (codes.FirstOrDefault(c => !available.Exists(s => s.Code == c)) is { } unknown)
        {
            throw new NotFoundException(L.T("Služba", "Service"), unknown);
        }

        foreach (var item in available)
        {
            var wanted = codes.Contains(item.Code, StringComparer.Ordinal);
            if (wanted == person.HasService(item.Id))
            {
                continue;
            }

            if (wanted)
            {
                var service = await serviceTypes.GetByCodeAsync(item.Code, cancellationToken)
                    ?? throw new NotFoundException(L.T("Služba", "Service"), item.Code);
                person.AssignService(service, clock.Today, currentUser.PersonId);
            }
            else
            {
                person.RemoveService(item.Id);
            }

            auditLog.Add(AuditLogEntry.Create(
                wanted ? AuditAction.ServiceAssigned : AuditAction.ServiceRemoved, currentUser.PersonId, person.Id, item.Code, clock.Now));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Role, které si kostel přidal sám.</summary>
    private async Task<IReadOnlyList<ServiceTypeDto>> ListChurchRolesAsync(CancellationToken cancellationToken) =>
        [.. (await serviceTypes.ListAsync(includeInactive: false, cancellationToken)).Where(s => s.Kind == ServiceKind.Role)];

    private async Task<Person> LoadAsync(Guid personId, CancellationToken cancellationToken) =>
        await people.GetAsync(personId, cancellationToken) ?? throw new NotFoundException(L.T("Člověk", "Person"), personId);
}
