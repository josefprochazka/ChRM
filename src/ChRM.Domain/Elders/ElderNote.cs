using ChRM.Domain.Common;

namespace ChRM.Domain.Elders;

/// <summary>Zápis ze schůze staršovstva – vidí a píše jen role Starší (a admin).</summary>
public sealed class ElderNote : OrganizationScopedEntity
{
    public const int TitleMaxLength = 200;
    public const int BodyMaxLength = 20000;

    private ElderNote()
    {
    }

    /// <summary>Den schůze.</summary>
    public DateOnly MeetingOn { get; private set; }

    public string Title { get; private set; } = null!;

    public string Body { get; private set; } = null!;

    public Guid AuthorPersonId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public static ElderNote Create(DateOnly meetingOn, string title, string body, Guid authorPersonId, DateTimeOffset now)
    {
        var note = new ElderNote { AuthorPersonId = authorPersonId, CreatedAt = now };
        note.SetContent(meetingOn, title, body);
        return note;
    }

    public void Edit(DateOnly meetingOn, string title, string body, DateTimeOffset now)
    {
        SetContent(meetingOn, title, body);
        UpdatedAt = now;
    }

    private void SetContent(DateOnly meetingOn, string title, string body)
    {
        MeetingOn = meetingOn;
        Title = Guard.Required(title, TitleMaxLength, L.T("Nadpis", "Title"));
        Body = Guard.Required(body, BodyMaxLength, L.T("Text zápisu", "Note text"));
    }
}
