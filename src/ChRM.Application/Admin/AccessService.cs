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
                [.. RolePermissions.Effective(effectiveRoles, currentUser.Modules).Order(StringComparer.Ordinal)],
                [.. ServiceSections.RequiredServiceCodes
                    .Where(section => row.HasAccess && (isAdmin || serviceCodes.Contains(section.Value)))
                    .Select(section => section.Key)]);
        })];
    }

    public async Task<PermissionOverviewDto> GetOverviewAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);

        var roles = Roles.All
            .Select(role => new RolePermissionsDto(
                role,
                [.. Permissions.All.Where(RolePermissions.ForRole(role).Contains).Select(p => new PermissionDto(p, Permissions.Describe(p)))]))
            .ToList();
        var sections = ServiceSections.RequiredServiceCodes.Select(s => new ServiceSectionDto(s.Key, s.Value)).ToList();

        return new PermissionOverviewDto(roles, sections, await people.CountActiveAdminsAsync(cancellationToken));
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
