using ChRM.Domain.Common;

namespace ChRM.Domain.Schedule;

/// <summary>
/// Den v rozpisu (obvykle neděle, ale jde přidat i jiný den – Štědrý den, Velký pátek).
/// Neděle bez záznamu se v rozpisu zobrazují samy; záznam vzniká, až se do dne něco zapíše.
/// </summary>
public sealed class ScheduleDay : OrganizationScopedEntity
{
    public const int TitleMaxLength = 200;
    public const int NoteMaxLength = 1000;

    private readonly List<ScheduleEntry> _entries = [];

    private ScheduleDay()
    {
    }

    public DateOnly Date { get; private set; }

    /// <summary>Nadpis dne, např. „Vánoční bohoslužba“ nebo „Večeře Páně“.</summary>
    public string? Title { get; private set; }

    public string? Note { get; private set; }

    /// <summary>Den přidaný ručně (ne neděle) – po vyprázdnění se nemaže sám.</summary>
    public bool IsExtra { get; private set; }

    public IReadOnlyCollection<ScheduleEntry> Entries => _entries;

    public static ScheduleDay Create(DateOnly date, bool isExtra) =>
        new() { Date = date, IsExtra = isExtra && date.DayOfWeek != DayOfWeek.Sunday };

    public void SetInfo(string? title, string? note)
    {
        Title = Guard.Optional(title, TitleMaxLength, L.T("Nadpis", "Title"));
        Note = Guard.Optional(note, NoteMaxLength, L.T("Poznámka", "Note"));
    }

    public ScheduleEntry GetOrAddEntry(Guid columnId)
    {
        var entry = _entries.FirstOrDefault(e => e.ColumnId == columnId);
        if (entry is null)
        {
            entry = ScheduleEntry.Create(Id, columnId);
            _entries.Add(entry);
        }

        return entry;
    }

    public ScheduleEntry? FindEntry(Guid columnId) => _entries.FirstOrDefault(e => e.ColumnId == columnId);

    public void RemoveEntry(ScheduleEntry entry) => _entries.Remove(entry);
}
