using ChRM.Application.Elders;
using ChRM.Domain.Elders;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence.Repositories;

internal sealed class ElderBoardRepository(ChrmDbContext db) : IElderBoardRepository
{
    public async Task<IReadOnlyList<ElderMeeting>> ListMeetingsAsync(int? take, CancellationToken cancellationToken)
    {
        IQueryable<ElderMeeting> meetings = db.ElderMeetings.OrderByDescending(m => m.Date);
        return await (take is { } count ? meetings.Take(count) : meetings).ToListAsync(cancellationToken);
    }

    public Task<ElderMeeting?> GetMeetingAsync(Guid id, CancellationToken cancellationToken) =>
        db.ElderMeetings.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<bool> MeetingExistsAsync(DateOnly date, Guid? exceptId, CancellationToken cancellationToken) =>
        db.ElderMeetings.AnyAsync(m => m.Date == date && m.Id != exceptId, cancellationToken);

    public async Task<IReadOnlyList<ElderAgendaItem>> ListItemsAsync(IReadOnlyList<Guid>? meetingIds, CancellationToken cancellationToken)
    {
        var items = meetingIds is null
            ? db.ElderAgendaItems.Where(i => i.MeetingId == null)
            : db.ElderAgendaItems.Where(i => i.MeetingId != null && meetingIds.Contains(i.MeetingId.Value));
        return await items.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToListAsync(cancellationToken);
    }

    public Task<ElderAgendaItem?> GetItemAsync(Guid id, CancellationToken cancellationToken) =>
        db.ElderAgendaItems.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ElderCase>> ListCasesAsync(CancellationToken cancellationToken) =>
        await db.ElderCases.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).ToListAsync(cancellationToken);

    public Task<ElderCase?> GetCaseAsync(Guid id, CancellationToken cancellationToken) =>
        db.ElderCases.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ElderTask>> ListTasksAsync(bool onlyOpen, CancellationToken cancellationToken) =>
        await db.ElderTasks.Where(t => !onlyOpen || !t.Done)
            .OrderByDescending(t => t.Date).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id)
            .ToListAsync(cancellationToken);

    public Task<ElderTask?> GetTaskAsync(Guid id, CancellationToken cancellationToken) =>
        db.ElderTasks.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<string>> ListItemImportKeysAsync(CancellationToken cancellationToken) =>
        await db.ElderAgendaItems.Where(i => i.ImportKey != null).Select(i => i.ImportKey!).ToListAsync(cancellationToken);

    public void Add(object entity) => db.Add(entity);

    public void Remove(object entity) => db.Remove(entity);
}