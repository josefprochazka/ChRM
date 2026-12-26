using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Domain.Audit;

namespace ChRM.Application.ServiceTypes;

/// <summary>Kdo začne vést kapelu nebo skupinku, dostane k tomu i označení, ať ho jde najít v „Kdo je kdo“.</summary>
internal sealed class LeaderLabels(
    IPersonRepository people, IServiceTypeRepository serviceTypes, IAuditLog auditLog, ICurrentUser currentUser, IAppClock clock)
{
    /// <summary>Přidá označení (uloží se s ostatními změnami volajícího).</summary>
    public async Task AddAsync(Guid personId, string code, CancellationToken cancellationToken)
    {
        var label = await serviceTypes.GetByCodeAsync(code, cancellationToken);
        var person = await people.GetAsync(personId, cancellationToken);
        if (label is not { IsActive: true } || person is null || person.IsArchived || person.HasService(label.Id))
        {
            return;
        }

        person.AssignService(label, clock.Today, currentUser.PersonId);
        auditLog.Add(AuditLogEntry.Create(AuditAction.ServiceAssigned, currentUser.PersonId, personId, label.Code, clock.Now));
    }
}
