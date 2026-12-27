using ChRM.Domain.Common;

namespace ChRM.Domain.Forum;

/// <summary>Téma ve fóru „Šalomounovo sloupoví“ – založit ho a odpovídat smí každý v kostele, i nečlen.</summary>
public sealed class ForumTopic : OrganizationScopedEntity
{
    public const int TitleMaxLength = 200;
    public const int BodyMaxLength = 4000;

    private ForumTopic()
    {
    }

    public string Title { get; private set; } = null!;

    public string Body { get; private set; } = null!;

    public Guid AuthorPersonId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Poslední příspěvek – podle něj se témata řadí.</summary>
    public DateTimeOffset LastActivityAt { get; private set; }

    public static ForumTopic Create(string title, string body, Guid authorPersonId, DateTimeOffset now) => new()
    {
        Title = Guard.Required(title, TitleMaxLength, L.T("Nadpis", "Title")),
        Body = Guard.Required(body, BodyMaxLength, L.T("Text", "Text")),
        AuthorPersonId = authorPersonId,
        CreatedAt = now,
        LastActivityAt = now,
    };

    public ForumReply Reply(string body, Guid authorPersonId, DateTimeOffset now)
    {
        LastActivityAt = now;
        return ForumReply.Create(Id, body, authorPersonId, now);
    }
}
