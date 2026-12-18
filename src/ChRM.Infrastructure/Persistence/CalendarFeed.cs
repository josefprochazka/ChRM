using ChRM.Application.Common;
using ChRM.Application.Schedule;
using ChRM.Infrastructure.Persistence.Repositories;
using ChRM.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence;

/// <summary>Kalendář služeb pro odběr v telefonu – bez přihlášení, jen podle tajného tokenu (dá se kdykoli vyměnit).</summary>
public interface ICalendarFeed
{
    Task<string?> GetAsync(string token, CancellationToken cancellationToken);
}

internal sealed class CalendarFeed(ChrmDbContext db, TenantContext tenant, IAppClock clock) : ICalendarFeed
{
    public async Task<string?> GetAsync(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 64)
        {
            return null;
        }

        var person = await db.People.IgnoreQueryFilters([ChrmDbContext.TenantFilter]).AsNoTracking()
            .Where(p => p.CalendarToken == token && p.HasAccess && p.ArchivedAt == null)
            .Join(db.Organizations.Where(o => o.BlockedAt == null), p => p.OrganizationId, o => o.Id, (p, o) => new { p.Id, p.OrganizationId, o.Name })
            .FirstOrDefaultAsync(cancellationToken);
        if (person is null)
        {
            return null;
        }

        tenant.Use(person.OrganizationId);
        var today = clock.Today;
        var duties = await new ScheduleRepository(db).ListDutiesAsync(person.Id, today.AddDays(-60), today.AddDays(365), cancellationToken);
        return CalendarWriter.Write(person.Name, duties, clock.Now);
    }
}
