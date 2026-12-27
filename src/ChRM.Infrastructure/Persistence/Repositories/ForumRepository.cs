using ChRM.Application.Forum;
using ChRM.Application.People;
using ChRM.Domain.Forum;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence.Repositories;

internal sealed class ForumRepository(ChrmDbContext db) : IForumRepository
{
    public async Task<IReadOnlyList<ForumTopicListItemDto>> ListAsync(CancellationToken cancellationToken) =>
        await db.ForumTopics.AsNoTracking()
            .OrderByDescending(t => t.LastActivityAt)
            .Join(db.People, t => t.AuthorPersonId, a => a.Id, (t, a) => new ForumTopicListItemDto(
                t.Id,
                t.Title,
                new PersonRefDto(a.Id, a.FirstName, a.LastName),
                t.CreatedAt,
                t.LastActivityAt,
                db.ForumReplies.Count(r => r.TopicId == t.Id)))
            .ToListAsync(cancellationToken);

    public async Task<ForumTopicDto?> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var replies = await db.ForumReplies.AsNoTracking()
            .Where(r => r.TopicId == id)
            .OrderBy(r => r.CreatedAt)
            .Join(db.People, r => r.AuthorPersonId, a => a.Id, (r, a) => new ForumReplyDto(
                r.Id, r.Body, new PersonRefDto(a.Id, a.FirstName, a.LastName), r.CreatedAt))
            .ToListAsync(cancellationToken);

        return await db.ForumTopics.AsNoTracking()
            .Where(t => t.Id == id)
            .Join(db.People, t => t.AuthorPersonId, a => a.Id, (t, a) => new ForumTopicDto(
                t.Id, t.Title, t.Body, new PersonRefDto(a.Id, a.FirstName, a.LastName), t.CreatedAt, replies))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<ForumTopic?> GetTopicAsync(Guid id, CancellationToken cancellationToken) =>
        db.ForumTopics.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<ForumReply?> GetReplyAsync(Guid topicId, Guid id, CancellationToken cancellationToken) =>
        db.ForumReplies.FirstOrDefaultAsync(r => r.TopicId == topicId && r.Id == id, cancellationToken);

    public void Add(ForumTopic topic) => db.ForumTopics.Add(topic);

    public void Add(ForumReply reply) => db.ForumReplies.Add(reply);

    public void Remove(ForumTopic topic) => db.ForumTopics.Remove(topic);

    public void Remove(ForumReply reply) => db.ForumReplies.Remove(reply);
}
