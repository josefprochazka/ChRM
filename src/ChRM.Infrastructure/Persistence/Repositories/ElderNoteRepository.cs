using ChRM.Application.Elders;
using ChRM.Application.People;
using ChRM.Domain.Elders;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence.Repositories;

internal sealed class ElderNoteRepository(ChrmDbContext db) : IElderNoteRepository
{
    public Task<ElderNote?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.ElderNotes.FirstOrDefaultAsync(n => n.Id == id, cancellationToken);

    public void Add(ElderNote note) => db.ElderNotes.Add(note);

    public void Remove(ElderNote note) => db.ElderNotes.Remove(note);

    public async Task<IReadOnlyList<ElderNoteListItemDto>> ListAsync(CancellationToken cancellationToken) =>
        await db.ElderNotes.AsNoTracking()
            .OrderByDescending(n => n.MeetingOn)
            .ThenByDescending(n => n.CreatedAt)
            .Join(db.People, n => n.AuthorPersonId, a => a.Id, (n, a) => new ElderNoteListItemDto(
                n.Id,
                n.MeetingOn,
                n.Title,
                new PersonRefDto(a.Id, a.FirstName, a.LastName, a.ShowNickname ? a.Nickname : null),
                n.CreatedAt,
                n.UpdatedAt))
            .ToListAsync(cancellationToken);

    public Task<ElderNoteDto?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.ElderNotes.AsNoTracking()
            .Where(n => n.Id == id)
            .Join(db.People, n => n.AuthorPersonId, a => a.Id, (n, a) => new ElderNoteDto(
                n.Id,
                n.MeetingOn,
                n.Title,
                n.Body,
                new PersonRefDto(a.Id, a.FirstName, a.LastName, a.ShowNickname ? a.Nickname : null),
                n.CreatedAt,
                n.UpdatedAt,
                n.Revision))
            .FirstOrDefaultAsync(cancellationToken);
}
