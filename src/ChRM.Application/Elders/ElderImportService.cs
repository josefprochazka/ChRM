using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Elders;

namespace ChRM.Application.Elders;

public interface IElderImportService
{
    /// <summary>Bez <paramref name="commit"/> jen náhled.</summary>
    /// <param name="aliases">Kdo je kdo: jméno ze sheetu → člověk. Použije se jen pro tenhle import, k člověku se nic neuloží.</param>
    Task<ElderImportResultDto> ImportAsync(Stream file, IReadOnlyDictionary<string, Guid> aliases, bool commit, CancellationToken cancellationToken);
}

/// <summary>
/// Převod sheetu staršovstva. Jde pustit opakovaně: setkání, která už v appce jsou, i řádky, které už jednou přišly,
/// přeskočí a nic nepřepíše.
/// </summary>
internal sealed class ElderImportService(
    IElderBoardRepository board,
    IPersonRepository people,
    ITableReader reader,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock) : IElderImportService
{
    public async Task<ElderImportResultDto> ImportAsync(
        Stream file, IReadOnlyDictionary<string, Guid> aliases, bool commit, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.EldersNotes);
        ArgumentNullException.ThrowIfNull(aliases);
        var sheet = ElderSheetParser.Parse(await reader.ReadSheetsAsync(file, ElderSheetParser.SheetCount, cancellationToken), clock.Today);

        var everyone = await people.ListAllAsync(cancellationToken);
        foreach (var id in aliases.Values.Where(id => everyone.All(p => p.Id != id)))
        {
            throw new NotFoundException(L.T("Člověk", "Person"), id);
        }

        var names = new ElderNameResolver(everyone, await ElderBoardService.ElderIdsAsync(people, cancellationToken), aliases);
        var created = new List<object>();
        int meetings = 0, items = 0, topics = 0, cases = 0, tasks = 0, skipped = 0;

        var existingDates = (await board.ListMeetingsAsync(null, cancellationToken)).Select(m => m.Date).ToHashSet();
        foreach (var source in sheet.Meetings)
        {
            if (!existingDates.Add(source.Date))
            {
                skipped++;
                continue;
            }

            var meeting = ElderMeeting.Create(source.Date, source.StartMinutes);
            created.Add(meeting);
            meetings++;
            for (var index = 0; index < source.Items.Count; index++)
            {
                var row = source.Items[index];
                var (topic, comment) = FitTopic(row.Topic, row.Comment);
                var item = ElderAgendaItem.Create(meeting.Id, index, topic, names.Who(row.Who), row.Minutes);
                item.SetComment(comment);
                item.SetDecision(row.Decision);
                item.SetDone(row.Done);
                created.Add(item);
                items++;
            }
        }

        var itemKeys = (await board.ListItemImportKeysAsync(cancellationToken)).ToHashSet(StringComparer.Ordinal);
        var backlog = await board.ListItemsAsync(null, cancellationToken);
        var order = backlog.Count == 0 ? 0 : backlog.Max(i => i.SortOrder) + 1;
        foreach (var text in sheet.Topics)
        {
            if (!itemKeys.Add(text))
            {
                skipped++;
                continue;
            }

            var (topic, comment) = FitTopic(text, null);
            var item = ElderAgendaItem.Create(null, order++, topic, importKey: text);
            item.SetComment(comment);
            created.Add(item);
            topics++;
        }

        // Stejný čas by pořadí rozházel, proto každý další řádek o kousek později.
        var now = clock.Now;
        var caseKeys = (await board.ListCasesAsync(cancellationToken)).Select(c => c.ImportKey).ToHashSet(StringComparer.Ordinal);
        foreach (var source in sheet.Cases)
        {
            var key = $"{source.Kind}|{source.Name}";
            if (!caseKeys.Add(key))
            {
                skipped++;
                continue;
            }

            var item = ElderCase.Create(source.Kind, names.Subject(source.Name), now.AddMilliseconds(created.Count), key);
            item.SetResponsible(names.Who(source.Responsible));
            item.SetStep1(names.Who(source.Step1));
            item.SetStep2(names.Who(source.Step2));
            item.SetStep3(names.Who(source.Step3));
            item.SetNote(source.Note);
            created.Add(item);
            cases++;
        }

        var taskKeys = (await board.ListTasksAsync(onlyOpen: false, cancellationToken)).Select(t => t.ImportKey).ToHashSet(StringComparer.Ordinal);
        foreach (var source in sheet.Tasks)
        {
            var key = $"{source.Date:yyyy-MM-dd}|{source.Text}";
            if (!taskKeys.Add(key))
            {
                skipped++;
                continue;
            }

            var task = ElderTask.Create(source.Date, names.Who(source.Who), source.Text, now.AddMilliseconds(created.Count), key);
            task.SetNote(source.Note);
            task.SetDone(source.Done);
            created.Add(task);
            tasks++;
        }

        if (commit)
        {
            created.ForEach(board.Add);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new ElderImportResultDto(commit, meetings, items, topics, cases, tasks, skipped, names.Unknown, sheet.Warnings);
    }

    /// <summary>Moc dlouhé téma se zkrátí a celé zůstane v komentáři.</summary>
    private static (string? Topic, string? Comment) FitTopic(string? topic, string? comment)
    {
        if (topic is not { Length: > ElderAgendaItem.TopicMaxLength })
        {
            return (topic, comment);
        }

        return ($"{topic[..(ElderAgendaItem.TopicMaxLength - 1)]}…", comment is null ? topic : $"{topic}\n{comment}");
    }
}
