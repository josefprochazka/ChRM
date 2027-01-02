using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Application.Authorization;
using ChRM.Domain.Audit;
using ChRM.Domain.People;
using ChRM.Domain.Services;

namespace ChRM.Application.ServiceTypes;

/// <summary>Kdo začne vést kapelu nebo skupinku, dostane k tomu i označení, ať ho jde najít v „Role a štítky“.</summary>
internal sealed class LeaderLabels(
    IPersonRepository people, IServiceTypeRepository serviceTypes, IAuditLog auditLog, ICurrentUser currentUser, IAppClock clock)
{
    /// <summary>Přidá označení (uloží se s ostatními změnami volajícího).</summary>
    public async Task AddAsync(Guid personId, string code, CancellationToken cancellationToken)
    {
        var label = await serviceTypes.GetByCodeAsync(code, cancellationToken);
        var person = await people.GetAsync(personId, cancellationToken);

        // Vedoucí kapely je i role a tu smí přidělit jen správce – korunka od někoho jiného zůstane jen označením v kapele.
        if (label?.IsGuardedRole == true && !currentUser.HasPermission(Permissions.AccessManage))
        {
            return;
        }

        if (label is not { IsActive: true } || person is null || person.IsArchived || person.HasService(label.Id))
        {
            return;
        }

        person.AssignService(label, clock.Today, currentUser.PersonId);
        auditLog.Add(AuditLogEntry.Create(AuditAction.ServiceAssigned, currentUser.PersonId, personId, label.Code, clock.Now));
        await serviceTypes.AddImpliedAsync(person, label, clock.Today, currentUser.PersonId, cancellationToken);
    }
}

/// <summary>Vedoucí kapely je vždy zároveň Hudebník – jediné místo, kde se to doplňuje.</summary>
internal static class ImpliedServices
{
    public static async Task AddImpliedAsync(
        this IServiceTypeRepository serviceTypes, Person person, ServiceType added, DateOnly today, Guid assignedBy, CancellationToken cancellationToken)
    {
        if (added.Code == WellKnownServices.BandLeader
            && await serviceTypes.GetByCodeAsync(WellKnownServices.Musician, cancellationToken) is { } musician
            && !person.HasService(musician.Id))
        {
            person.AssignService(musician, today, assignedBy);
        }
    }

    /// <summary>Hudebník nejde odebrat tomu, kdo je vedoucí kapely.</summary>
    public static async Task EnsureNotImpliedAsync(
        this IServiceTypeRepository serviceTypes, Person person, ServiceType removed, CancellationToken cancellationToken)
    {
        if (removed.Code == WellKnownServices.Musician
            && await serviceTypes.GetByCodeAsync(WellKnownServices.BandLeader, cancellationToken) is { } leader
            && person.HasService(leader.Id))
        {
            throw new Domain.Common.DomainException(L.T(
                "Vedoucí kapely je vždy i hudebník. Nejdřív mu odeber roli Vedoucí kapely.",
                "A band leader is always a musician too. Remove the Band leader role first."));
        }
    }
}
