using ChRM.Application.Chat;
using ChRM.Application.People;
using ChRM.Domain.Chat;
using ChRM.Domain.People;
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
        var ids = found.ToDictionary(x => x.m.Id, x => Ids(x.m.Mentions));
        var all = ids.Values.SelectMany(i => i).Distinct().ToList();
        var names = all.Count == 0 ? [] : await Refs(db.People.AsNoTracking().Where(p => all.Contains(p.Id))).ToDictionaryAsync(p => p.Id, cancellationToken);
        return [.. found.Select(x => new ChatMessageDto(
            x.m.Id, x.m.Body, x.Author, x.m.CreatedAt, x.m.Passages?.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? [], x.m.Translation,
            [.. ids[x.m.Id].Select(names.GetValueOrDefault).OfType<PersonRefDto>()]))];
    }

    public async Task<IReadOnlyList<PersonRefDto>> ListPeopleAsync(bool onlyAuthors, CancellationToken cancellationToken)
    {
        var people = db.People.AsNoTracking().Where(p => p.HasAccess && p.UserId != null && p.ArchivedAt == null);
        if (onlyAuthors)
        {
            people = people.Where(p => db.ChatMessages.Any(m => m.AuthorPersonId == p.Id));
        }

        return await Refs(people.OrderBy(p => p.FirstName).ThenBy(p => p.LastName)).ToListAsync(cancellationToken);
    }

    public async Task<UnreadDto> CountUnreadAsync(bool aboutBible, Guid personId, CancellationToken cancellationToken)
    {
        var since = await db.People.Where(p => p.Id == personId)
            .Select(p => (aboutBible ? p.BibleChatSeenAt : p.ChatSeenAt) ?? p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        var unread = db.ChatMessages.Where(m => m.AboutBible == aboutBible && m.AuthorPersonId != personId && m.CreatedAt > since);
        var me = $";{personId:D};";
        return new UnreadDto(
            await unread.CountAsync(cancellationToken),
            await unread.CountAsync(m => m.Mentions != null && m.Mentions.Contains(me), cancellationToken));
    }

    // Přímý UPDATE – nesmí zvednout verzi osoby, jinak by správci padalo ukládání jejích údajů.
    public Task MarkSeenAsync(bool aboutBible, Guid personId, DateTimeOffset until, CancellationToken cancellationToken) =>
        aboutBible
            ? db.People.Where(p => p.Id == personId && (p.BibleChatSeenAt == null || p.BibleChatSeenAt < until))
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.BibleChatSeenAt, until), cancellationToken)
            : db.People.Where(p => p.Id == personId && (p.ChatSeenAt == null || p.ChatSeenAt < until))
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.ChatSeenAt, until), cancellationToken);

    private static IQueryable<PersonRefDto> Refs(IQueryable<Person> people) =>
        people.Select(p => new PersonRefDto(p.Id, p.FirstName, p.LastName, p.ShowNickname ? p.Nickname : null));

    private static List<Guid> Ids(string? list) => [.. (list ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse)];

    public Task<ChatMessage?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.ChatMessages.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public void Add(ChatMessage message) => db.ChatMessages.Add(message);

    public void Remove(ChatMessage message) => db.ChatMessages.Remove(message);
}
