using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Audit;
using ChRM.Domain.People;
using ChRM.Domain.Schedule;

namespace ChRM.Application.Schedule;

public sealed record ScheduleImportColumnDto(string Header, string ColumnName, bool IsNew, ScheduleColumnKind Kind);

public sealed record ScheduleImportResultDto(
    bool Committed,
    int Days,
    int FilledCells,
    int SkippedCells,
    int MatchedPeople,
    IReadOnlyList<string> NewPeople,
    IReadOnlyList<string> UnknownNames,
    IReadOnlyList<ScheduleImportColumnDto> Columns,
    IReadOnlyList<string> Warnings);

public interface IScheduleImportService
{
    /// <summary>Náhled – nic neuloží, jen řekne, co by se stalo.</summary>
    Task<ScheduleImportResultDto> PreviewAsync(IReadOnlyList<string[]> table, bool createMissingPeople, CancellationToken cancellationToken);

    Task<ScheduleImportResultDto> ImportAsync(IReadOnlyList<string[]> table, bool createMissingPeople, CancellationToken cancellationToken);
}

/// <summary>
/// Převod existujícího Google Sheetu do ChRM jedním krokem: sloupce se spárují (chybějící se založí),
/// jména se přiřadí lidem (chybějící lidi lze založit). Vyplněné buňky v ChRM se nikdy nepřepisují.
/// </summary>
internal sealed class ScheduleImportService(
    IScheduleRepository schedule,
    IPersonRepository people,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock) : IScheduleImportService
{
    public const int MaxRows = 2000;

    public Task<ScheduleImportResultDto> PreviewAsync(IReadOnlyList<string[]> table, bool createMissingPeople, CancellationToken cancellationToken) =>
        RunAsync(table, createMissingPeople, commit: false, cancellationToken);

    public Task<ScheduleImportResultDto> ImportAsync(IReadOnlyList<string[]> table, bool createMissingPeople, CancellationToken cancellationToken) =>
        RunAsync(table, createMissingPeople, commit: true, cancellationToken);

    private async Task<ScheduleImportResultDto> RunAsync(
        IReadOnlyList<string[]> table, bool createMissingPeople, bool commit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(table);
        currentUser.EnsurePermission(Permissions.ScheduleSetup);
        if (table.Count > MaxRows)
        {
            throw new DomainException(L.T($"Tabulka může mít nejvýš {MaxRows} řádků.", $"The table can have at most {MaxRows} rows."));
        }

        var columns = (await schedule.GetColumnsAsync(cancellationToken)).ToList();
        var sheet = ScheduleSheetParser.Parse(table, [.. columns.Select(c => (c.Id, c.Name))], clock.Today);
        if (sheet.Rows.Count == 0)
        {
            throw new DomainException(L.T("V tabulce nejsou žádné řádky s datem.", "The table has no rows with a date."));
        }

        // Sloupce: existující, nebo nově založené (barvy se střídají).
        var columnByIndex = new Dictionary<int, ScheduleColumn>();
        var nextOrder = columns.Count == 0 ? 0 : columns.Max(c => c.SortOrder) + 1;
        foreach (var mapping in sheet.Columns)
        {
            var column = mapping.ExistingColumnId is { } id ? columns.First(c => c.Id == id) : null;
            if (column is null)
            {
                var color = ScheduleColumn.Colors[nextOrder % ScheduleColumn.Colors.Count];
                column = ScheduleColumn.Create(mapping.Name, HintFrom(mapping), color, mapping.Kind, nextOrder++, null, false);
                if (commit)
                {
                    schedule.AddColumn(column);
                }
            }

            columnByIndex[mapping.Index] = column;
        }

        // Lidé: párování jmen, případně založení chybějících.
        var everyone = await people.ListAllAsync(cancellationToken);
        var matcher = new PersonNameMatcher(everyone.Where(p => !p.IsArchived).Select(p => (p.Id, p.FirstName, p.LastName)));
        var newPeople = new List<string>();
        var unknown = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var matched = new HashSet<Guid>();

        var existingDays = (await schedule.GetDaysAsync(sheet.Rows.Min(r => r.Date), sheet.Rows.Max(r => r.Date), cancellationToken))
            .ToDictionary(d => d.Date);
        int filled = 0, skipped = 0;

        foreach (var row in sheet.Rows)
        {
            existingDays.TryGetValue(row.Date, out var day);
            foreach (var (index, raw) in row.Cells)
            {
                var column = columnByIndex[index];
                if (day?.FindEntry(column.Id) is { IsEmpty: false })
                {
                    skipped++;
                    continue;
                }

                var personIds = new List<Guid>();
                string? text = raw;
                if (column.Kind == ScheduleColumnKind.People)
                {
                    var cell = ScheduleSheetParser.SplitNames(raw);
                    text = cell.Note;
                    foreach (var name in cell.Names)
                    {
                        var personId = matcher.Match(name);
                        if (personId is null && createMissingPeople)
                        {
                            var parts = name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                            var person = Person.Create(parts[0], parts.Length > 1 ? parts[1] : null, null, MembershipStatus.Member, null, clock.Now);
                            if (commit)
                            {
                                people.Add(person);
                            }

                            matcher.Add(person.Id, person.FirstName, person.LastName);
                            newPeople.Add(name);
                            personId = person.Id;
                        }

                        if (personId is { } id)
                        {
                            personIds.Add(id);
                            matched.Add(id);
                        }
                        else
                        {
                            unknown.Add(name);

                            // Neznámé jméno nesmí zmizet – zůstane v textu buňky.
                            text ??= raw;
                        }
                    }
                }

                filled++;
                if (commit)
                {
                    if (day is null)
                    {
                        day = ScheduleDay.Create(row.Date, isExtra: true);
                        schedule.AddDay(day);
                        existingDays[row.Date] = day;
                    }

                    var entry = day.GetOrAddEntry(column.Id);
                    entry.SetPeople(personIds);
                    entry.SetText(text);
                }
            }
        }

        if (commit)
        {
            auditLog.Add(AuditLogEntry.Create(
                AuditAction.ScheduleImported, currentUser.PersonId, null, $"days={sheet.Rows.Count}; cells={filled}; people={newPeople.Count}", clock.Now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new ScheduleImportResultDto(
            commit,
            sheet.Rows.Count,
            filled,
            skipped,
            matched.Count - newPeople.Count,
            newPeople,
            [.. unknown],
            [.. sheet.Columns.Select(c => new ScheduleImportColumnDto(c.Header, columnByIndex[c.Index].Name, c.ExistingColumnId is null, columnByIndex[c.Index].Kind))],
            sheet.Warnings);
    }

    private static string? HintFrom(ScheduleSheetParser.ColumnMapping mapping)
    {
        var rest = mapping.Header.Length > mapping.Name.Length ? mapping.Header[mapping.Name.Length..].Trim(' ', '–', '—', '-') : null;
        return string.IsNullOrWhiteSpace(rest) ? null : rest[..Math.Min(rest.Length, ScheduleColumn.HintMaxLength)];
    }
}
