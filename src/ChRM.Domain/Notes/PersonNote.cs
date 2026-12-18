using ChRM.Domain.Common;

namespace ChRM.Domain.Notes;

/// <summary>Poznámka k člověku – zápis postupu (citlivé údaje, přístup jen podle oprávnění).</summary>
public sealed class PersonNote : OrganizationScopedEntity
{
    public const int TextMaxLength = 4000;

    private PersonNote()
    {
    }

    public Guid PersonId { get; private set; }

    public Guid AuthorPersonId { get; private set; }

    public string Text { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public static PersonNote Create(Guid personId, Guid authorPersonId, string text, DateTimeOffset now) =>
        new()
        {
            PersonId = personId,
            AuthorPersonId = authorPersonId,
            Text = Guard.Required(text, TextMaxLength, L.T("Text poznámky", "Note text")),
            CreatedAt = now,
        };

    public void Edit(string text, DateTimeOffset now)
    {
        Text = Guard.Required(text, TextMaxLength, L.T("Text poznámky", "Note text"));
        UpdatedAt = now;
    }
}
