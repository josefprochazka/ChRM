using ChRM.Domain.Common;

namespace ChRM.Domain.Forum;

/// <summary>Odpověď v tématu fóra.</summary>
public sealed class ForumReply : OrganizationScopedEntity
{
    private ForumReply()
    {
    }

    public Guid TopicId { get; private set; }

    public string Body { get; private set; } = null!;

    public Guid AuthorPersonId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    internal static ForumReply Create(Guid topicId, string body, Guid authorPersonId, DateTimeOffset now) => new()
    {
        TopicId = topicId,
        Body = Guard.Required(body, ForumTopic.BodyMaxLength, L.T("Text", "Text")),
        AuthorPersonId = authorPersonId,
        CreatedAt = now,
    };
}
