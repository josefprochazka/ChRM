using ChRM.Domain.Common;

namespace ChRM.Domain.Elders;

public enum ElderCaseKind
{
    /// <summary>Otazníky – postupuje se po stupních.</summary>
    Question,

    /// <summary>Noví lidé.</summary>
    Newcomer,

    /// <summary>Ztracení.</summary>
    Lost,
}

/// <summary>Člověk (nebo rodina), o kterém starší mluví: kdo se mu věnuje a v jakém je stupni.</summary>
public sealed class ElderCase : OrganizationScopedEntity
{
    public const int NoteMaxLength = 10_000;

    private ElderCase()
    {
    }

    public ElderCaseKind Kind { get; private set; }

    /// <summary>O koho jde: lidé z appky, nebo jen jméno („sousedka od…“).</summary>
    public ElderWho Subject { get; private set; } = ElderWho.Nobody;

    public ElderWho Responsible { get; private set; } = ElderWho.Nobody;

    /// <summary>Kdo to řeší v 1. stupni.</summary>
    public ElderWho Step1 { get; private set; } = ElderWho.Nobody;

    public ElderWho Step2 { get; private set; } = ElderWho.Nobody;

    public ElderWho Step3 { get; private set; } = ElderWho.Nobody;

    public string? Note { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public string? ImportKey { get; private set; }

    public static ElderCase Create(ElderCaseKind kind, ElderWho subject, DateTimeOffset now, string? importKey = null)
    {
        var item = new ElderCase { CreatedAt = now, ImportKey = importKey };
        item.SetKind(kind);
        item.SetSubject(subject);
        return item;
    }

    public void SetKind(ElderCaseKind kind) =>
        Kind = Enum.IsDefined(kind) ? kind : throw new DomainException(L.T("Neznámá skupina.", "Unknown group."));

    public void SetSubject(ElderWho subject)
    {
        var clean = ElderWho.Clean(subject);
        Subject = clean.IsEmpty || clean.Everyone
            ? throw new DomainException(L.T("Vyber člověka, nebo napiš jméno.", "Choose a person or type a name."))
            : clean;
    }

    public void SetResponsible(ElderWho who) => Responsible = ElderWho.Clean(who);

    public void SetStep1(ElderWho who) => Step1 = ElderWho.Clean(who);

    public void SetStep2(ElderWho who) => Step2 = ElderWho.Clean(who);

    public void SetStep3(ElderWho who) => Step3 = ElderWho.Clean(who);

    public void SetNote(string? note) => Note = Guard.Optional(note, NoteMaxLength, L.T("Poznámka", "Note"));
}

/// <summary>Úkol ze staršovstva.</summary>
public sealed class ElderTask : OrganizationScopedEntity
{
    public const int TextMaxLength = 5_000;
    public const int NoteMaxLength = 10_000;

    private ElderTask()
    {
    }

    /// <summary>Kdy byl zadaný (den setkání).</summary>
    public DateOnly Date { get; private set; }

    public ElderWho Who { get; private set; } = ElderWho.Nobody;

    public string Text { get; private set; } = null!;

    public string? Note { get; private set; }

    public bool Done { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public string? ImportKey { get; private set; }

    public static ElderTask Create(DateOnly date, ElderWho? who, string text, DateTimeOffset now, string? importKey = null)
    {
        var task = new ElderTask { Date = date, CreatedAt = now, ImportKey = importKey };
        task.SetWho(who);
        task.SetText(text);
        return task;
    }

    public void SetDate(DateOnly date) => Date = date;

    public void SetWho(ElderWho? who) => Who = ElderWho.Clean(who);

    public void SetText(string text) => Text = Guard.Required(text, TextMaxLength, L.T("Úkol", "Task"));

    public void SetNote(string? note) => Note = Guard.Optional(note, NoteMaxLength, L.T("Poznámka", "Note"));

    public void SetDone(bool done) => Done = done;
}