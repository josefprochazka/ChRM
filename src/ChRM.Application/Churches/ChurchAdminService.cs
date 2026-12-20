using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Audit;
using ChRM.Domain.People;
using FluentValidation;

namespace ChRM.Application.Churches;

public interface IChurchAdminService
{
    Task<ChurchSettingsDto> GetSettingsAsync(CancellationToken cancellationToken);

    Task<ChurchSettingsDto> UpdateAsync(UpdateChurchRequest request, CancellationToken cancellationToken);

    Task<ChurchSettingsDto> RegenerateInviteCodeAsync(CancellationToken cancellationToken);

    /// <summary>Které moduly kostel používá (vypnuté nejsou v menu a nikdo k nim nemá přístup).</summary>
    Task<ChurchSettingsDto> SetModulesAsync(SetModulesRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<JoinRequestDto>> ListJoinRequestsAsync(CancellationToken cancellationToken);

    Task ApproveAsync(Guid requestId, ApproveJoinRequest request, CancellationToken cancellationToken);

    Task RejectAsync(Guid requestId, CancellationToken cancellationToken);
}

/// <summary>Nastavení kostela a vyřizování žádostí o vstup (admin aktuálního kostela).</summary>
internal sealed class ChurchAdminService(
    IOrganizationRepository organizations,
    IJoinRequestRepository joinRequests,
    IPersonRepository people,
    IAccountService accounts,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<UpdateChurchRequest> updateValidator,
    IValidator<SetModulesRequest> modulesValidator) : IChurchAdminService
{
    public async Task<ChurchSettingsDto> GetSettingsAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ChurchManage);
        var church = await organizations.GetCurrentAsync(cancellationToken);
        return new ChurchSettingsDto(
            church.Id, church.Name, church.City, church.InviteCode, await joinRequests.CountPendingAsync(cancellationToken), church.CreatedAt, church.Modules);
    }

    public async Task<ChurchSettingsDto> SetModulesAsync(SetModulesRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ChurchManage);
        await modulesValidator.ValidateAndThrowAsync(request, cancellationToken);

        var church = await organizations.GetCurrentAsync(cancellationToken);
        church.SetModules(request.Modules);
        auditLog.Add(AuditLogEntry.Create(AuditAction.ModulesChanged, currentUser.PersonId, null, string.Join(", ", church.Modules), clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetSettingsAsync(cancellationToken);
    }

    public async Task<ChurchSettingsDto> UpdateAsync(UpdateChurchRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ChurchManage);
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var church = await organizations.GetCurrentAsync(cancellationToken);
        church.Rename(request.Name, request.City);
        auditLog.Add(AuditLogEntry.Create(AuditAction.ChurchRenamed, currentUser.PersonId, null, null, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetSettingsAsync(cancellationToken);
    }

    public async Task<ChurchSettingsDto> RegenerateInviteCodeAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ChurchManage);
        var church = await organizations.GetCurrentAsync(cancellationToken);
        church.RegenerateInviteCode();
        auditLog.Add(AuditLogEntry.Create(AuditAction.InviteLinkRegenerated, currentUser.PersonId, null, null, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetSettingsAsync(cancellationToken);
    }

    public Task<IReadOnlyList<JoinRequestDto>> ListJoinRequestsAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        return joinRequests.ListPendingAsync(cancellationToken);
    }

    public async Task ApproveAsync(Guid requestId, ApproveJoinRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        var joinRequest = await joinRequests.GetAsync(requestId, cancellationToken)
            ?? throw new NotFoundException(L.T("Žádost", "Request"), requestId);

        if (await people.FindByUserAsync(joinRequest.UserId, cancellationToken) is not null)
        {
            throw new ConflictException(L.T("Tento účet už v kostele je.", "This account is already in the church."));
        }

        Person person;
        if (request.ExistingPersonId is { } existingId)
        {
            person = await people.GetAsync(existingId, cancellationToken) ?? throw new NotFoundException(L.T("Člověk", "Person"), existingId);
            if (person.UserId is not null)
            {
                throw new ConflictException(L.T("Tento člověk už má propojený jiný účet.", "This person is already linked to another account."));
            }

            person.FillMissing(joinRequest.Email, null, clock.Now);
        }
        else
        {
            await EnsureEmailIsFreeAsync(joinRequest.Email, cancellationToken);
            person = Person.Create(joinRequest.FirstName, joinRequest.LastName, joinRequest.Email, MembershipStatus.NonMember, clock.Today, clock.Now);
            people.Add(person);
        }

        person.LinkUser(joinRequest.UserId, clock.Now);
        person.GrantAccess(clock.Now);
        joinRequest.Approve(person.Id, currentUser.PersonId, clock.Now);
        auditLog.Add(AuditLogEntry.Create(AuditAction.JoinRequestApproved, currentUser.PersonId, person.Id, null, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var church = await organizations.GetCurrentAsync(cancellationToken);
        await accounts.NotifyJoinApprovedAsync(joinRequest.UserId, church.Name, cancellationToken);
    }

    public async Task RejectAsync(Guid requestId, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        var joinRequest = await joinRequests.GetAsync(requestId, cancellationToken)
            ?? throw new NotFoundException(L.T("Žádost", "Request"), requestId);
        joinRequest.Reject(currentUser.PersonId, clock.Now);
        auditLog.Add(AuditLogEntry.Create(AuditAction.JoinRequestRejected, currentUser.PersonId, null, null, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureEmailIsFreeAsync(string email, CancellationToken cancellationToken)
    {
        var normalized = Person.NormalizeEmail(email);
        if (normalized is not null && await people.EmailExistsAsync(normalized, null, cancellationToken))
        {
            throw new ConflictException(L.T(
                "Člověk s tímto e-mailem už v seznamu je – propoj žádost s ním.",
                "A person with this e-mail is already in the list – link the request to them."));
        }
    }
}
