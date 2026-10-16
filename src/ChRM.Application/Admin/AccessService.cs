using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.Domain.Common;
using FluentValidation;

namespace ChRM.Application.Admin;

public interface IAccessService
{
    Task<IReadOnlyList<AdminUserDto>> ListUsersAsync(CancellationToken cancellationToken);

    Task<PermissionOverviewDto> GetOverviewAsync(CancellationToken cancellationToken);

    Task GrantAccessAsync(Guid personId, GrantAccessRequest request, CancellationToken cancellationToken);

    Task RevokeAccessAsync(Guid personId, CancellationToken cancellationToken);

    Task ResendInvitationAsync(Guid personId, CancellationToken cancellationToken);

    Task SetRolesAsync(Guid personId, SetRolesRequest request, CancellationToken cancellationToken);

    Task<PagedResult<AuditEntryDto>> ListAuditAsync(int page, int pageSize, CancellationToken cancellationToken);
}

/// <summary>
/// Správa přístupů a rolí (jen admin). Každá změna jde do auditního záznamu
/// a odebrání přístupu okamžitě zneplatní přihlášení.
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
            var roles = row.HasAccess && account is not null ? account.Roles : [];
            var serviceCodes = row.Services.Select(s => s.Code).ToHashSet(StringComparer.Ordinal);
            var isAdmin = roles.Contains(Roles.Admin);

            return new AdminUserDto(
                row.PersonId,
                row.FirstName,
                row.LastName,
                row.Email,
                row.MembershipStatus,
                row.HasAccess,
                row.IsArchived,
                row.Services,
                roles,
                account is null ? null : new AccountStatusDto(account.HasPassword, account.HasGoogleLogin, account.EmailConfirmed, account.IsLockedOut),
                [.. RolePermissions.ForRoles(roles).Order(StringComparer.Ordinal)],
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
                [.. RolePermissions.ForRole(role).Order(StringComparer.Ordinal).Select(p => new PermissionDto(p, Permissions.Descriptions[p]))]))
            .ToList();
        var sections = ServiceSections.RequiredServiceCodes.Select(s => new ServiceSectionDto(s.Key, s.Value)).ToList();

        return new PermissionOverviewDto(roles, sections, await accounts.CountActiveAdminsAsync(cancellationToken));
    }

    public async Task GrantAccessAsync(Guid personId, GrantAccessRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        var person = await people.GetAsync(personId, cancellationToken) ?? throw new NotFoundException("Člověk", personId);

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            person.GrantAccess(clock.Now);
            auditLog.Add(AuditLogEntry.Create(AuditAction.AccessGranted, currentUser.PersonId, personId, null, clock.Now));
            await unitOfWork.SaveChangesAsync(ct);
            await accounts.EnsureAccountAsync(person, ct);
        }, cancellationToken);

        if (request.SendInvitation)
        {
            await ResendInvitationAsync(personId, cancellationToken);
        }
    }

    public async Task RevokeAccessAsync(Guid personId, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        var person = await people.GetAsync(personId, cancellationToken) ?? throw new NotFoundException("Člověk", personId);
        if (!person.HasAccess)
        {
            return;
        }

        await LastAdminGuard.EnsureNotLastAdminAsync(accounts, personId, cancellationToken);

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            person.RevokeAccess(clock.Now);
            auditLog.Add(AuditLogEntry.Create(AuditAction.AccessRevoked, currentUser.PersonId, personId, null, clock.Now));
            await unitOfWork.SaveChangesAsync(ct);
            await accounts.InvalidateSessionsAsync(personId, ct);
        }, cancellationToken);
    }

    public async Task ResendInvitationAsync(Guid personId, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        var person = await people.GetAsync(personId, cancellationToken) ?? throw new NotFoundException("Člověk", personId);
        if (!person.HasAccess)
        {
            throw new DomainException("Pozvánku lze poslat jen člověku s přístupem.");
        }

        await accounts.SendInvitationAsync(personId, cancellationToken);
        auditLog.Add(AuditLogEntry.Create(AuditAction.InvitationSent, currentUser.PersonId, personId, null, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task SetRolesAsync(Guid personId, SetRolesRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        await setRolesValidator.ValidateAndThrowAsync(request, cancellationToken);

        var person = await people.GetAsync(personId, cancellationToken) ?? throw new NotFoundException("Člověk", personId);
        if (!person.HasAccess)
        {
            throw new DomainException("Role lze přidělit jen člověku s přístupem.");
        }

        // Každý s přístupem je minimálně Clen.
        var desired = request.Roles.Append(Roles.Member).ToHashSet(StringComparer.Ordinal);
        var current = (await accounts.GetRolesAsync(personId, cancellationToken)).ToHashSet(StringComparer.Ordinal);
        var toAdd = desired.Except(current).ToList();
        var toRemove = current.Except(desired).ToList();

        if (toRemove.Contains(Roles.Admin))
        {
            await LastAdminGuard.EnsureNotLastAdminAsync(accounts, personId, cancellationToken);
        }

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            foreach (var role in toAdd)
            {
                await accounts.AddToRoleAsync(personId, role, ct);
                auditLog.Add(AuditLogEntry.Create(AuditAction.RoleAdded, currentUser.PersonId, personId, role, clock.Now));
            }

            foreach (var role in toRemove)
            {
                await accounts.RemoveFromRoleAsync(personId, role, ct);
                auditLog.Add(AuditLogEntry.Create(AuditAction.RoleRemoved, currentUser.PersonId, personId, role, clock.Now));
            }

            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);
    }

    public Task<PagedResult<AuditEntryDto>> ListAuditAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AuditRead);
        return auditLog.ListAsync(Math.Max(page, 1), Math.Clamp(pageSize, 1, 200), cancellationToken);
    }
}
