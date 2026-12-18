using ChRM.Domain.Common;

namespace ChRM.Domain.Schedule;

/// <summary>„Tuto neděli nebudu“ – člověk si to zapíše sám a ten, kdo plánuje, to vidí při výběru lidí.</summary>
public sealed class Unavailability : OrganizationScopedEntity
{
    public const int NoteMaxLength = 200;

    private Unavailability()
    {
    }

    public Guid PersonId { get; private set; }

    public DateOnly Date { get; private set; }

    public string? Note { get; private set; }

    public static Unavailability Create(Guid personId, DateOnly date, string? note) =>
        new() { PersonId = personId, Date = date, Note = Guard.Optional(note, NoteMaxLength, L.T("Poznámka", "Note")) };

    public void SetNote(string? note) => Note = Guard.Optional(note, NoteMaxLength, L.T("Poznámka", "Note"));
}
