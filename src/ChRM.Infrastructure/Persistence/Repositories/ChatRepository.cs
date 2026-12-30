using ChRM.Application.Chat;
using ChRM.Application.People;
using ChRM.Domain.Chat;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence.Repositories;

internal sealed class ChatRepository(ChrmDbContext db) : IChatRepository
{
    public async Task<IReadOnlyList<ChatMessageDto>> ListAsync(bool aboutBible, string? chapter, DateTimeOffset? before, int count, CancellationToken cancellationToken)
    {
        var messages = db.ChatMessages.AsNoTracking().Where(m => m.AboutBible == aboutBible);
        if (chapter is not null)
        {
            var (whole, verses) = ($";{chapter};", $";{chapter}:");
            messages = messages.Where(m => m.Passages != null && (m.Passages.Contains(whole) || m.Passages.Contains(verses)));
        }

        if (before is { } limit)
        {
            messages = messages.Where(m => m.CreatedAt < limit);
        }

        var found = await messages
            .Join(db.People, m => m.AuthorPersonId, a => a.Id, (m, a) => new { m, a })
            .OrderByDescending(x => x.m.CreatedAt).ThenByDescending(x => x.m.Id)
            .Take(count)
            .Select(x => new
            {
                x.m,
                Author = new PersonRefDto(x.a.Id, x.a.FirstName, x.a.LastName, x.a.ShowNickname ? x.a.Nickname : null),
            })
            .ToListAsync(cancellationToken);
        return [.. found.Select(x => new ChatMessageDto(
            x.m.Id, x.m.Body, x.Author, x.m.CreatedAt, x.m.Passages?.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? [], x.m.Translation))];
    }

    public Task<ChatMessage?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.ChatMessages.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public void Add(ChatMessage message) => db.ChatMessages.Add(message);

    public void Remove(ChatMessage message) => db.ChatMessages.Remove(message);
}
