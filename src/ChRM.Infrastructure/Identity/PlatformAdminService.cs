using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Application.Platform;
using ChRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Identity;

/// <summary>
/// Správa platformy: kostely jen jako čísla (žádná jména lidí), blokace a úplné smazání.
/// </summary>
internal sealed class PlatformAdminService(ChrmDbContext db, ICurrentUser currentUser, IAppClock clock) : IPlatformAdminService
{
    private const string Filter = ChrmDbContext.TenantFilter;

    public async Task<PlatformOverviewDto> GetOverviewAsync(CancellationToken cancellationToken)
    {
        EnsurePlatformAdmin();
        var people = db.People.IgnoreQueryFilters([Filter]);
        var items = await db.Organizations.AsNoTracking()
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new PlatformChurchDto(
                o.Id,
                o.Name,
                o.City,
                o.CreatedAt,
                o.BlockedAt != null,
                people.Count(p => p.OrganizationId == o.Id && p.HasAccess && p.ArchivedAt == null),
                people.Count(p => p.OrganizationId == o.Id && p.ArchivedAt == null)))
            .ToListAsync(cancellationToken);

        return new PlatformOverviewDto(await db.Users.CountAsync(cancellationToken), items.Count, items);
    }

    public async Task SetBlockedAsync(Guid churchId, bool blocked, CancellationToken cancellationToken)
    {
        EnsurePlatformAdmin();
        var church = await db.Organizations.FirstOrDefaultAsync(o => o.Id == churchId, cancellationToken)
            ?? throw new NotFoundException(L.T("Kostel", "Church"), churchId);
        if (blocked)
        {
            church.Block(clock.Now);
        }
        else
        {
            church.Unblock();
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    // Ukázka: hromadné mazání bez načítání do paměti (ExecuteDeleteAsync) v jedné transakci, v pořadí podle cizích klíčů.
    public async Task DeleteAsync(Guid churchId, CancellationToken cancellationToken)
    {
        EnsurePlatformAdmin();
        if (!await db.Organizations.AnyAsync(o => o.Id == churchId, cancellationToken))
        {
            throw new NotFoundException(L.T("Kostel", "Church"), churchId);
        }

        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await db.ScheduleEntryPeople.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.ScheduleEntries.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.ScheduleDays.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.ScheduleColumns.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.BandRotationChanges.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.BandRotations.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.Unavailability.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.Attendance.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.GroupMemberships.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.Groups.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.Notes.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.CareAssignments.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.ElderAgendaItems.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.ElderMeetings.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.ElderCases.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.ElderTasks.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.PersonServices.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.AuditLog.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.ChatMessages.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.RoleRequests.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.JoinRequests.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.People.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.ServiceTypes.IgnoreQueryFilters([Filter]).Where(x => x.OrganizationId == churchId).ExecuteDeleteAsync(cancellationToken);
            await db.Users.Where(u => u.CurrentOrganizationId == churchId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.CurrentOrganizationId, (Guid?)null), cancellationToken);
            await db.Organizations.Where(o => o.Id == churchId).ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    private void EnsurePlatformAdmin()
    {
        if (!currentUser.IsPlatformAdmin)
        {
            throw new ForbiddenAccessException();
        }
    }
}
