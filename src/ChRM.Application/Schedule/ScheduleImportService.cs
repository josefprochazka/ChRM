using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.Songs;
using ChRM.Domain.Audit;
using ChRM.Domain.People;
using ChRM.Domain.Schedule;
using ChRM.Domain.Songs;

namespace ChRM.Application.Schedule;

/// <param name="IsNew">Sloupec v ChRM není: buď se založí, nebo (viz <paramref name="IsSkipped"/>) vynechá.</param>
public sealed record ScheduleImportColumnDto(string Header, string ColumnName, bool IsNew, ScheduleColumnKind Kind, bool IsSkipped);

/// <summary>Buňka, která se od minulého nahrání v sheetu změnila.</summary>
public sealed record ScheduleImportChangeDto(DateOnly Date, string Column, string? Old, string? New);

public sealed record ScheduleImportResultDto(
    bool Committed,
    int Days,
    int FilledCells,
    int SkippedCells,
    int UnchangedCells,
    int MatchedPeople,
    int SongDays,
    IReadOnlyList<string> NewPeople,
    IReadOnlyList<string> UnknownNames,
    IReadOnlyList<ScheduleImportColumnDto> Columns,
    IReadOnlyList<ScheduleImportChangeDto> Changes,
    IReadOnlyList<string> Warnings);

public sealed record ScheduleImportOptions(bool CreateMissingPeople, bool SkipNewColumns);

public sealed record AssignAliasRequest(string Name, Guid PersonId);

public interface IScheduleImportService
{
    /// <summary>Náhled – nic neuloží, jen řekne, co by se stalo.</summary>
    Task<ScheduleImportResultDto> PreviewAsync(IReadOnlyList<string[]> table, ScheduleImportOptions options, CancellationToken cancellationToken);

    Task<ScheduleImportResultDto> ImportAsync(IReadOnlyList<string[]> table, ScheduleImportOptions options, CancellationToken cancellationToken);

    /// <summary>„Pepík je Václav Novák“ – jméno ze sheetu si zapamatuje jako přezdívku.</summary>
    Task AssignAliasAsync(AssignAliasRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Převod a opakovaná synchronizace z Google Sheetu. Sloupce se spárují, jména se přiřadí lidem, písně proběhlých
/// nedělí se zapíšou do Písní. U každé buňky si pamatuje, co v sheetu bylo minule: přenese jen to, co se v sheetu
/// změnilo, a buňky vyplněné ručně v ChRM nechá být.
/// </summary>
internal sealed class ScheduleImportService(
    IScheduleRepository schedule,
    IPersonRepository people,
    ISongRepository songs,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock) : IScheduleImportService
{
    public const int MaxRows = 2000;

    public Task<ScheduleImportResultDto> PreviewAsync(IReadOnlyList<string[]> table, ScheduleImportOptions options, CancellationToken cancellationToken) =>
        RunAsync(table, options, commit: false, cancellationToken);

    public Task<ScheduleImportResultDto> ImportAsync(IReadOnlyList<string[]> table, ScheduleImportOptions options, CancellationToken cancellationToken) =>
        RunAsync(table, options, commit: true, cancellationToken);

    public async Task AssignAliasAsync(AssignAliasRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        currentUser.EnsurePermission(Permissions.ScheduleSetup);
        var everyone = await people.ListAllAsync(cancellationToken);
        var person = everyone.FirstOrDefault(p => p.Id == request.PersonId && !p.IsArchived)
            ?? throw new NotFoundException(L.T("Člověk", "Person"), request.PersonId);

        var key = ScheduleSheetParser.Normalize(request.Name ?? string.Empty);
        foreach (var other in everyone.Where(p => p != person))
        {
            var rest = other.Nicknames.Where(n => ScheduleSheetParser.Normalize(n) != key).ToList();
            if (rest.Count < other.Nicknames.Count)
            {
                other.SetNickname(string.Join(", ", rest), clock.Now);
            }
        }

        // Překlep ve jméně („Davod“ místo „David“) se nesmí začít ukazovat v rozpisu – první zůstane jméno.
        var firstName = person.FirstName.Split(' ')[0];
        if (person.Nicknames.Count == 0 && firstName.Length == key.Length
            && TextDistance.Between(ScheduleSheetParser.Normalize(firstName), key) == 1)
        {
            person.AddNickname(firstName, clock.Now);
        }

        person.AddNickname(request.Name ?? string.Empty, clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<ScheduleImportResultDto> RunAsync(
        IReadOnlyList<string[]> table, ScheduleImportOptions options, bool commit, CancellationToken cancellationToken)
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

        var warnings = sheet.Warnings.ToList();
        var columnByIndex = MapColumns(sheet, columns, options, commit);

        // Lidé: párování jmen, případně založení chybějících.
        var everyone = await people.ListAllAsync(cancellationToken);
        var nameById = everyone.ToDictionary(p => p.Id, p => p.FullName);
        var matcher = new PersonNameMatcher(everyone.Where(p => !p.IsArchived).Select(p => (p.Id, p.FirstName, p.LastName)));
        foreach (var person in everyone.Where(p => !p.IsArchived))
        {
            foreach (var nickname in person.Nicknames)
            {
                matcher.AddNickname(person.Id, nickname);
            }
        }

        var newPeople = new List<string>();
        var unknown = new Dictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
        var matched = new HashSet<Guid>();

        DateOnly from = sheet.Rows.Min(r => r.Date), to = sheet.Rows.Max(r => r.Date);
        var existingDays = (await schedule.GetDaysAsync(from, to, cancellationToken)).ToDictionary(d => d.Date);
        var songSync = await SongSync.LoadAsync(songs, currentUser.HasPermission(Permissions.SongsEdit), clock.Today, cancellationToken);
        var changes = new List<ScheduleImportChangeDto>();
        int filled = 0, skipped = 0, unchanged = 0;

        foreach (var row in sheet.Rows)
        {
            var songCells = columnByIndex
                .Where(c => c.Value.SongSlot is not null && row.Cells.ContainsKey(c.Key))
                .ToDictionary(c => c.Value.SongSlot!.Value, c => row.Cells[c.Key]);
            var songsRecorded = songSync.Handle(row.Date, songCells, warnings);

            existingDays.TryGetValue(row.Date, out var day);
            foreach (var (index, column) in columnByIndex)
            {
                if (column.SongSlot is not null && songsRecorded)
                {
                    // Dřívější plán (text) právě nahradil zápis písní.
                    if (commit && songSync.NewPlays.Any(p => p.PlayedOn == row.Date) && day?.FindEntry(column.Id) is { } planned)
                    {
                        day.RemoveEntry(planned);
                    }

                    continue;
                }

                var raw = row.Cells.GetValueOrDefault(index);
                var entry = day?.FindEntry(column.Id);
                if (raw is null)
                {
                    // V sheetu smazáno: smaže se jen to, co ze sheetu přišlo.
                    if (entry is { ImportedText: { } removed })
                    {
                        changes.Add(new ScheduleImportChangeDto(row.Date, column.Name, removed, null));
                        if (commit)
                        {
                            day!.RemoveEntry(entry);
                        }
                    }

                    continue;
                }

                var (personIds, text) = column.Kind == ScheduleColumnKind.People ? ReadPeople(raw) : ([], raw);
                if (entry is { IsEmpty: false })
                {
                    if (entry.ImportedText is null)
                    {
                        skipped++;
                        continue;
                    }

                    if (entry.ImportedText == raw)
                    {
                        unchanged++;

                        // Sheet je stejný, ale mezitím přibyla přezdívka → doplnit člověka k textu.
                        if (commit && entry.Text == raw && personIds.Count > entry.People.Count && entry.People.All(p => personIds.Contains(p.PersonId)))
                        {
                            entry.SetPeople(personIds);
                            entry.SetText(text);
                        }

                        continue;
                    }

                    var old = entry.Text ?? string.Join(", ", entry.People.OrderBy(p => p.SortOrder).Select(p => nameById.GetValueOrDefault(p.PersonId)));
                    changes.Add(new ScheduleImportChangeDto(row.Date, column.Name, old, raw));
                }
                else
                {
                    filled++;
                }

                if (commit)
                {
                    if (day is null)
                    {
                        day = ScheduleDay.Create(row.Date, isExtra: true);
                        schedule.AddDay(day);
                        existingDays[row.Date] = day;
                    }

                    var target = day.GetOrAddEntry(column.Id);
                    target.SetPeople(personIds);
                    target.SetText(text);
                    target.MarkImported(raw);
                }
            }
        }

        if (commit)
        {
            songs.AddPlays(songSync.NewPlays);
            auditLog.Add(AuditLogEntry.Create(
                AuditAction.ScheduleImported,
                currentUser.PersonId,
                null,
                $"cells={filled}; changes={changes.Count}; people={newPeople.Count}; songs={songSync.Days}",
                clock.Now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new ScheduleImportResultDto(
            commit,
            sheet.Rows.Count(r => r.Cells.Count > 0),
            filled,
            skipped,
            unchanged,
            matched.Count - newPeople.Count,
            songSync.Days,
            newPeople,
            [.. unknown.OrderByDescending(n => n.Value).ThenBy(n => n.Key, StringComparer.CurrentCulture).Select(n => n.Key)],
            [.. sheet.Columns
                .Where(c => c.ExistingColumnId is not null || HasData(sheet, c))
                .Select(c => new ScheduleImportColumnDto(
                    c.Header,
                    columnByIndex.TryGetValue(c.Index, out var column) ? column.Name : c.Name,
                    c.ExistingColumnId is null,
                    column?.Kind ?? c.Kind,
                    column is null))],
            changes,
            warnings);

        (List<Guid> PersonIds, string? Text) ReadPeople(string raw)
        {
            var cell = ScheduleSheetParser.SplitNames(raw);
            var ids = new List<Guid>();
            var text = cell.Note;
            foreach (var name in cell.Names)
            {
                var personId = matcher.Match(name);
                if (personId is null && options.CreateMissingPeople)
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
                    ids.Add(id);
                    matched.Add(id);
                }
                else
                {
                    unknown[name] = unknown.GetValueOrDefault(name) + 1;

                    // Neznámé jméno nesmí zmizet – zůstane v textu buňky.
                    text ??= raw;
                }
            }

            return ([.. ids.Distinct()], text);
        }
    }

    /// <summary>Sloupce sheetu → sloupce ChRM. Chybějící se založí (barvy se střídají), nebo vynechají; prázdné se nezakládají nikdy.</summary>
    private Dictionary<int, ScheduleColumn> MapColumns(
        ScheduleSheetParser.ParsedSheet sheet, List<ScheduleColumn> columns, ScheduleImportOptions options, bool commit)
    {
        var result = new Dictionary<int, ScheduleColumn>();
        var nextOrder = columns.Count == 0 ? 0 : columns.Max(c => c.SortOrder) + 1;
        foreach (var mapping in sheet.Columns)
        {
            var column = mapping.ExistingColumnId is { } id ? columns.First(c => c.Id == id) : null;
            if (column is null)
            {
                if (options.SkipNewColumns || !HasData(sheet, mapping))
                {
                    continue;
                }

                var color = ScheduleColumn.Colors[nextOrder % ScheduleColumn.Colors.Count];
                column = ScheduleColumn.Create(mapping.Name, HintFrom(mapping), color, mapping.Kind, nextOrder++, null, false);
                if (commit)
                {
                    schedule.AddColumn(column);
                }
            }

            // Dva sloupce sheetu se stejným cílem: platí první.
            if (!result.ContainsValue(column))
            {
                result[mapping.Index] = column;
            }
        }

        return result;
    }

    private static bool HasData(ScheduleSheetParser.ParsedSheet sheet, ScheduleSheetParser.ColumnMapping column) =>
        sheet.Rows.Any(r => r.Cells.ContainsKey(column.Index));

    private static string? HintFrom(ScheduleSheetParser.ColumnMapping mapping)
    {
        var rest = mapping.Header.Length > mapping.Name.Length ? mapping.Header[mapping.Name.Length..].Trim(' ', '–', '—', '-') : null;
        return string.IsNullOrWhiteSpace(rest) ? null : rest[..Math.Min(rest.Length, ScheduleColumn.HintMaxLength)];
    }

    /// <summary>
    /// Písně ze sheetu: proběhlá neděle bez zápisu se zapíše do Písní, budoucí zůstane v rozpisu jako text (plán).
    /// Existující zápis nikdy nemění – jen upozorní, když se od sheetu liší.
    /// </summary>
    private sealed class SongSync(SongTitleMatcher matcher, ILookup<DateOnly, SongPlay> plays, Dictionary<Guid, string> names, bool canRecord, DateOnly today)
    {
        public List<SongPlay> NewPlays { get; } = [];

        public int Days { get; private set; }

        public static async Task<SongSync> LoadAsync(ISongRepository songs, bool canRecord, DateOnly today, CancellationToken cancellationToken)
        {
            var all = await songs.ListAsync(cancellationToken);
            return new SongSync(
                new SongTitleMatcher(all.Select(s => (s.Id, s.Name))),
                (await songs.ListPlaysAsync(cancellationToken)).ToLookup(p => p.PlayedOn),
                all.ToDictionary(s => s.Id, s => s.Name),
                canRecord,
                today);
        }

        /// <summary>true = písně dne jsou (nebo teď budou) v Písních, do rozpisu se nepíšou.</summary>
        public bool Handle(DateOnly date, Dictionary<ScheduleSongSlot, string> cells, List<string> warnings)
        {
            var recorded = plays[date].OrderBy(p => p.Position == 0 ? int.MaxValue : p.Position).Select(p => p.SongId).ToList();
            if (cells.Count == 0 || (recorded.Count == 0 && (!canRecord || date > today)))
            {
                return recorded.Count > 0;
            }

            var parsed = cells.ToDictionary(c => c.Key, c => matcher.ParseCell(c.Value));
            var unknown = parsed.Values.SelectMany(p => p.Unknown).ToList();
            List<Guid> inOrder = [.. parsed.OrderBy(p => p.Key).SelectMany(p => p.Value.SongIds).Distinct()];
            var day = $"{date.Day}. {date.Month}. {date.Year}";
            if (recorded.Count > 0)
            {
                if (unknown.Count == 0 && !inOrder.SequenceEqual(recorded))
                {
                    warnings.Add(L.T(
                        $"{day}: v Písních je „{Titles(recorded)}“, v tabulce „{Titles(inOrder)}“. Zápis v Písních zůstává.",
                        $"{day}: Songs has “{Titles(recorded)}”, the sheet has “{Titles(inOrder)}”. The record in Songs stays."));
                }

                return true;
            }

            // Pořadí určuje sloupec, takže první a druhá píseň musí sedět – jinak by se ostatní posunuly.
            var complete = Count(ScheduleSongSlot.First) == 1
                && (Count(ScheduleSongSlot.Second) == 1 || (Count(ScheduleSongSlot.Second) == 0 && Count(ScheduleSongSlot.Rest) == 0));
            if (unknown.Count > 0 || !complete)
            {
                warnings.Add(unknown.Count > 0
                    ? L.T(
                        $"{day}: neznámá píseň „{string.Join("“, „", unknown)}“. Písně dne zůstanou v rozpisu jako text; přidej ji do Písní a nahraj soubor znovu.",
                        $"{day}: unknown song “{string.Join("”, “", unknown)}”. The day's songs stay in the rota as text; add it to Songs and upload again.")
                    : L.T(
                        $"{day}: chybí první nebo druhá píseň, písně dne zůstanou v rozpisu jako text.",
                        $"{day}: the first or second song is missing, the day's songs stay in the rota as text."));
                return false;
            }

            NewPlays.AddRange(inOrder.Select((id, index) => SongPlay.Create(id, date, index + 1)));
            Days++;
            return true;

            int Count(ScheduleSongSlot slot) => parsed.TryGetValue(slot, out var cell) ? cell.SongIds.Count : 0;
        }

        private string Titles(IEnumerable<Guid> ids) => string.Join(", ", ids.Select(id => names.GetValueOrDefault(id)));
    }
}
