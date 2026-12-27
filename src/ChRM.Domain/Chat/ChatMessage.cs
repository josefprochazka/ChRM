using ChRM.Domain.Common;

namespace ChRM.Domain.Chat;

/// <summary>Zpráva ve společném chatu kostela „Šalomounovo sloupoví“ – psát smí každý v kostele, i nečlen.</summary>
public sealed class ChatMessage : OrganizationScopedEntity
{
    public const int BodyMaxLength = 4000;

    private ChatMessage()
    {
    }

    public string Body { get; private set; } = null!;

    public Guid AuthorPersonId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static ChatMessage Create(string body, Guid authorPersonId, DateTimeOffset now) => new()
    {
        Body = Guard.Required(body, BodyMaxLength, L.T("Text", "Text")),
        AuthorPersonId = authorPersonId,
        CreatedAt = now,
    };
}
