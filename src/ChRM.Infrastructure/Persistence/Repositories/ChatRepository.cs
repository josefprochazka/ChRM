using ChRM.Application.Chat;
using ChRM.Application.People;
using ChRM.Domain.Chat;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence.Repositories;

internal sealed class ChatRepository(ChrmDbContext db) : IChatRepository
{
    public async Task<IReadOnlyList<ChatMessageDto>> ListAsync(DateTimeOffset? before, int count, CancellationToken cancellationToken)
    {
        var messages = db.ChatMessages.AsNoTracking();
        if (before is { } limit)
        {
            messages = messages.Where(m => m.CreatedAt < limit);
        }

        return await messages
            .Join(db.People, m => m.AuthorPersonId, a => a.Id, (m, a) => new { m, a })
            .OrderByDescending(x => x.m.CreatedAt).ThenByDescending(x => x.m.Id)
            .Take(count)
            .Select(x => new ChatMessageDto(
                x.m.Id,
                x.m.Body,
                new PersonRefDto(x.a.Id, x.a.FirstName, x.a.LastName, x.a.ShowNickname ? x.a.Nickname : null),
                x.m.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public Task<ChatMessage?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.ChatMessages.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public void Add(ChatMessage message) => db.ChatMessages.Add(message);

    public void Remove(ChatMessage message) => db.ChatMessages.Remove(message);
}
