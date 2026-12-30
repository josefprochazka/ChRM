using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.ServiceTypes;
using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.Domain.Common;
using ChRM.Domain.People;
using ChRM.Domain.Services;

namespace ChRM.Application.RoleRequests;

public enum RoleOptionState
{
    Free = 0,
    Pending = 1,
    Owned = 2,
}

/// <summary>O co si člověk může říct. Code = role uložená u osoby (Člen, Správce), nebo kód štítku.</summary>
public sealed record RoleOptionDto(string Code, string Name, ServiceKind Kind, string Color, RoleOptionState State);

/// <summary>Čekající žádost, jak ji vidí správce.</summary>
public sealed record RoleRequestDto(Guid Id, Guid PersonId, string FirstName, string LastName, string Code, string Name, string Color, DateTimeOffset CreatedAt, string? Nickname);

public sealed record CreateRoleRequests(IReadOnlyList<string> Codes);

/// <summary>Rozhodnutí o více žádostech najednou.</summary>
public sealed record DecideRoleRequests(IReadOnlyList<Guid> Ids, bool Approve);

public interface IRoleRequestService
{
    Task<IReadOnlyList<RoleOptionDto>> ListMyOptionsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<RoleOptionDto>> RequestAsync(CreateRoleRequests request, CancellationToken cancellationToken);

    Task<IReadOnlyList<RoleOptionDto>> CancelAsync(string code, CancellationToken cancellationToken);

    Task<IReadOnlyList<RoleRequestDto>> ListPendingAsync(CancellationToken cancellationToken);

    Task DecideAsync(DecideRoleRequests request, CancellationToken cancellationToken);
}

/// <summary>
/// Žádosti o role a štítky: lidé si řeknou sami, správce jen odklikává. Nabízí se všechno, co jde přidělit –
/// kromě Nečlena a Služebníka, ty vznikají automaticky.
/// </summary>
internal sealed class RoleRequestService(
    IRoleRequestRepository requests,
    IPersonRepository people,
    IServiceTypeRepository serviceTypes,
    IAccountService accounts,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock) : IRoleRequestService
{
    private static string MemberName => L.T("Člen", "Member");

    private static string AdminName => L.T("Správce", "Admin");

    public async Task<IReadOnlyList<RoleOptionDto>> ListMyOptionsAsync(CancellationToken cancellationToken)
    {
        var person = await LoadMeAsync(cancellationToken);
        var pending = (await requests.ListPendingOfAsync(person.Id, cancellationToken)).Select(r => r.Code).ToHashSet(StringComparer.Ordinal);

        RoleOptionState State(string code, bool owned) =>
            owned ? RoleOptionState.Owned : pending.Contains(code) ? RoleOptionState.Pending : RoleOptionState.Free;

        return
        [
            new RoleOptionDto(Roles.Member, MemberName, ServiceKind.Role, "indigo", State(Roles.Member, person.HasRole(Roles.Member))),
            new RoleOptionDto(Roles.Admin, AdminName, ServiceKind.Role, "rose", State(Roles.Admin, person.HasRole(Roles.Admin))),
            .. (await serviceTypes.ListAsync(includeInactive: false, cancellationToken))
                .Select(s => new RoleOptionDto(s.Code, s.Name, s.Kind, s.Color, State(s.Code, person.HasService(s.Id)))),
        ];
    }

    public async Task<IReadOnlyList<RoleOptionDto>> RequestAsync(CreateRoleRequests request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var options = (await ListMyOptionsAsync(cancellationToken)).ToDictionary(o => o.Code, StringComparer.Ordinal);
        List<string> requested = [];
        foreach (var code in (request.Codes ?? []).Distinct(StringComparer.Ordinal))
        {
            if (!options.TryGetValue(code, out var option))
            {
                throw new NotFoundException(L.T("Role", "Role"), code);
            }

            // Co už má, nebo o co už žádal, se podruhé neposílá.
            if (option.State == RoleOptionState.Free)
            {
                requests.Add(RoleRequest.Create(currentUser.PersonId, code, clock.Now));
                requested.Add(option.Name);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (requested.Count > 0)
        {
            // Jeden e-mail za celé odeslání, ne za každou roli zvlášť.
            await accounts.NotifyRolesRequestedAsync(await LoadMeAsync(cancellationToken), requested, cancellationToken);
        }

        return await ListMyOptionsAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RoleOptionDto>> CancelAsync(string code, CancellationToken cancellationToken)
    {
        foreach (var request in (await requests.ListPendingOfAsync(currentUser.PersonId, cancellationToken)).Where(r => r.Code == code))
        {
            requests.Remove(request);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ListMyOptionsAsync(cancellationToken);
    }

    public Task<IReadOnlyList<RoleRequestDto>> ListPendingAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        return requests.ListPendingAsync(cancellationToken);
    }

    public async Task DecideAsync(DecideRoleRequests request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.AccessManage);
        ArgumentNullException.ThrowIfNull(request);

        Dictionary<Guid, List<string>> decided = [];

        // Mezitím vyřízené (druhé okno, druhý správce) nebo zrušené žádosti se přeskočí.
        foreach (var item in await requests.GetPendingAsync(request.Ids ?? [], cancellationToken))
        {
            if (request.Approve)
            {
                await GrantAsync(item, cancellationToken);
            }

            item.Decide(request.Approve, currentUser.PersonId, clock.Now);
            if (!decided.TryGetValue(item.PersonId, out var names))
            {
                decided[item.PersonId] = names = [];
            }

            names.Add(await NameOfAsync(item.Code, cancellationToken));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Každý žadatel dostane jeden e-mail za celé rozhodnutí.
        foreach (var (personId, names) in decided)
        {
            if (await people.GetAsync(personId, cancellationToken) is { } person)
            {
                await accounts.NotifyRolesDecidedAsync(person, names, request.Approve, cancellationToken);
            }
        }
    }

    private async Task<string> NameOfAsync(string code, CancellationToken cancellationToken) => code switch
    {
        Roles.Member => MemberName,
        Roles.Admin => AdminName,
        _ => (await serviceTypes.GetByCodeAsync(code, cancellationToken))?.Name ?? code,
    };

    private async Task GrantAsync(RoleRequest request, CancellationToken cancellationToken)
    {
        var person = await people.GetAsync(request.PersonId, cancellationToken) ?? throw new NotFoundException(L.T("Člověk", "Person"), request.PersonId);
        if (Roles.Stored.Contains(request.Code, StringComparer.Ordinal))
        {
            if (!person.HasRole(request.Code))
            {
                person.SetRoles(person.Roles.Append(request.Code), clock.Now);
                auditLog.Add(AuditLogEntry.Create(AuditAction.RoleAdded, currentUser.PersonId, person.Id, request.Code, clock.Now));
            }

            return;
        }

        var service = await serviceTypes.GetByCodeAsync(request.Code, cancellationToken) ?? throw new NotFoundException(L.T("Štítek", "Tag"), request.Code);
        if (!person.HasService(service.Id))
        {
            person.AssignService(service, clock.Today, currentUser.PersonId);
            auditLog.Add(AuditLogEntry.Create(AuditAction.ServiceAssigned, currentUser.PersonId, person.Id, service.Code, clock.Now));
            await serviceTypes.AddImpliedAsync(person, service, clock.Today, currentUser.PersonId, cancellationToken);
        }
    }

    private async Task<Person> LoadMeAsync(CancellationToken cancellationToken) =>
        await people.GetAsync(currentUser.PersonId, cancellationToken) ?? throw new NotFoundException(L.T("Člověk", "Person"), currentUser.PersonId);
}
