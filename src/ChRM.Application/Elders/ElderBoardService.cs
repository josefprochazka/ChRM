using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Elders;
using ChRM.Domain.People;
using ChRM.Domain.Services;

namespace ChRM.Application.Elders;

public interface IElderBoardService
{
    Task<IReadOnlyList<ElderPersonDto>> ListPeopleAsync(CancellationToken cancellationToken);

    Task<ElderAgendaDto> GetAgendaAsync(int take, CancellationToken cancellationToken);

    /// <summary>Nové setkání rovnou s body „Zamyšlení“ a „Co se stalo?“.</summary>
    Task<Guid> CreateMeetingAsync(CreateElderMeetingRequest request, CancellationToken cancellationToken);

    Task UpdateMeetingAsync(Guid id, UpdateElderMeetingRequest request, CancellationToken cancellationToken);

    Task DeleteMeetingAsync(Guid id, CancellationToken cancellationToken);

    Task<Guid> CreateItemAsync(CreateElderItemRequest request, CancellationToken cancellationToken);

    Task UpdateItemAsync(Guid id, UpdateElderItemRequest request, CancellationToken cancellationToken);

    Task MoveItemAsync(Guid id, MoveElderItemRequest request, CancellationToken cancellationToken);

    Task DeleteItemAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ElderCaseDto>> ListCasesAsync(CancellationToken cancellationToken);

    Task<Guid> CreateCaseAsync(CreateElderCaseRequest request, CancellationToken cancellationToken);

    Task UpdateCaseAsync(Guid id, UpdateElderCaseRequest request, CancellationToken cancellationToken);

    Task DeleteCaseAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ElderTaskDto>> ListTasksAsync(CancellationToken cancellationToken);

    /// <summary>Nevyřešené úkoly přihlášeného (i ty, které mají všichni).</summary>
    Task<IReadOnlyList<ElderTaskDto>> ListMyTasksAsync(CancellationToken cancellationToken);

    Task<Guid> CreateTaskAsync(CreateElderTaskRequest request, CancellationToken cancellationToken);

    Task UpdateTaskAsync(Guid id, UpdateElderTaskRequest request, CancellationToken cancellationToken);

    Task DeleteTaskAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>
/// Agenda, lidé a úkoly staršovstva. Každá metoda začíná kontrolou práva – mají ho jen starší, vikář a správce.
/// Nic z toho záměrně nejde do auditu, mailů ani k osobě: kdo je tu zmíněný, se to nesmí dozvědět.
/// </summary>
internal sealed class ElderBoardService(
    IElderBoardRepository board,
    IPersonRepository people,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock) : IElderBoardService
{
    private const int MaxTake = 500;

    public async Task<IReadOnlyList<ElderPersonDto>> ListPeopleAsync(CancellationToken cancellationToken)
    {
        EnsureElder();
        var elders = await ElderIdsAsync(people, cancellationToken);
        return [.. (await people.ListAllAsync(cancellationToken))
            .OrderBy(p => p.FirstName, StringComparer.CurrentCulture)
            .ThenBy(p => p.LastName, StringComparer.CurrentCulture)
            .Select(p => new ElderPersonDto(
                p.Id, p.FirstName, p.LastName, p.Nickname, p.ShowNickname ? Person.FirstNickname(p.Nickname) : null, elders.Contains(p.Id), p.IsArchived))];
    }

    public async Task<ElderAgendaDto> GetAgendaAsync(int take, CancellationToken cancellationToken)
    {
        EnsureElder();
        take = Math.Clamp(take, 1, MaxTake);
        var meetings = await board.ListMeetingsAsync(take + 1, cancellationToken);
        var shown = meetings.Take(take).ToList();
        var items = (await board.ListItemsAsync([.. shown.Select(m => m.Id)], cancellationToken)).ToLookup(i => i.MeetingId);
        return new ElderAgendaDto(
            [.. shown.Select(m => new ElderMeetingDto(m.Id, m.Date, m.StartMinutes, [.. items[m.Id].Select(ToDto)]))],
            meetings.Count > take,
            [.. (await board.ListItemsAsync(null, cancellationToken)).Select(ToDto)]);
    }

    public async Task<Guid> CreateMeetingAsync(CreateElderMeetingRequest request, CancellationToken cancellationToken)
    {
        EnsureElder();
        await EnsureDateIsFreeAsync(request.Date, null, cancellationToken);
        var meeting = ElderMeeting.Create(request.Date, request.StartMinutes);
        board.Add(meeting);
        board.Add(ElderAgendaItem.Create(meeting.Id, 0, L.T("Zamyšlení", "Devotion"), minutes: 5));
        var news = ElderAgendaItem.Create(meeting.Id, 1, L.T("Co se stalo?", "What happened?"), ElderWho.All, 50);
        news.SetComment(L.T("Neděle, vize, skupiny, úkoly", "Sunday, vision, groups, tasks"));
        board.Add(news);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return meeting.Id;
    }

    public async Task UpdateMeetingAsync(Guid id, UpdateElderMeetingRequest request, CancellationToken cancellationToken)
    {
        EnsureElder();
        var meeting = await LoadMeetingAsync(id, cancellationToken);
        await EnsureDateIsFreeAsync(request.Date, id, cancellationToken);
        meeting.Set(request.Date, request.StartMinutes);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteMeetingAsync(Guid id, CancellationToken cancellationToken)
    {
        EnsureElder();
        board.Remove(await LoadMeetingAsync(id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> CreateItemAsync(CreateElderItemRequest request, CancellationToken cancellationToken)
    {
        EnsureElder();
        var siblings = await LoadSiblingsAsync(request.MeetingId, cancellationToken);
        var item = ElderAgendaItem.Create(request.MeetingId, siblings.Count == 0 ? 0 : siblings.Max(i => i.SortOrder) + 1, request.Topic);
        board.Add(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return item.Id;
    }

    public async Task UpdateItemAsync(Guid id, UpdateElderItemRequest request, CancellationToken cancellationToken)
    {
        EnsureElder();
        var item = await LoadItemAsync(id, cancellationToken);
        await EnsurePeopleExistAsync(cancellationToken, request.Who);
        if (request.Topic is not null)
        {
            item.SetTopic(request.Topic);
        }

        if (request.Who is not null)
        {
            item.SetWho(request.Who);
        }

        if (request.Comment is not null)
        {
            item.SetComment(request.Comment);
        }

        if (request.Minutes is not null)
        {
            item.SetMinutes(request.Minutes);
        }

        if (request.Done is { } done)
        {
            item.SetDone(done);
        }

        if (request.Decision is not null)
        {
            item.SetDecision(request.Decision);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task MoveItemAsync(Guid id, MoveElderItemRequest request, CancellationToken cancellationToken)
    {
        EnsureElder();
        var item = await LoadItemAsync(id, cancellationToken);
        var order = (await LoadSiblingsAsync(request.MeetingId, cancellationToken)).Where(i => i.Id != id).ToList();
        order.Insert(Math.Clamp(request.Position ?? order.Count, 0, order.Count), item);
        for (var index = 0; index < order.Count; index++)
        {
            order[index].MoveTo(request.MeetingId, index);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteItemAsync(Guid id, CancellationToken cancellationToken)
    {
        EnsureElder();
        board.Remove(await LoadItemAsync(id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ElderCaseDto>> ListCasesAsync(CancellationToken cancellationToken)
    {
        EnsureElder();
        return [.. (await board.ListCasesAsync(cancellationToken))
            .Select(c => new ElderCaseDto(c.Id, c.Kind, c.Subject, c.Responsible, c.Step1, c.Step2, c.Step3, c.Note))];
    }

    public async Task<Guid> CreateCaseAsync(CreateElderCaseRequest request, CancellationToken cancellationToken)
    {
        EnsureElder();
        await EnsurePeopleExistAsync(cancellationToken, request.Subject);
        var item = ElderCase.Create(request.Kind, request.Subject, clock.Now);
        board.Add(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return item.Id;
    }

    public async Task UpdateCaseAsync(Guid id, UpdateElderCaseRequest request, CancellationToken cancellationToken)
    {
        EnsureElder();
        var item = await LoadCaseAsync(id, cancellationToken);
        await EnsurePeopleExistAsync(cancellationToken, request.Subject, request.Responsible, request.Step1, request.Step2, request.Step3);
        if (request.Kind is { } kind)
        {
            item.SetKind(kind);
        }

        if (request.Subject is not null)
        {
            item.SetSubject(request.Subject);
        }

        if (request.Responsible is not null)
        {
            item.SetResponsible(request.Responsible);
        }

        if (request.Step1 is not null)
        {
            item.SetStep1(request.Step1);
        }

        if (request.Step2 is not null)
        {
            item.SetStep2(request.Step2);
        }

        if (request.Step3 is not null)
        {
            item.SetStep3(request.Step3);
        }

        if (request.Note is not null)
        {
            item.SetNote(request.Note);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteCaseAsync(Guid id, CancellationToken cancellationToken)
    {
        EnsureElder();
        board.Remove(await LoadCaseAsync(id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ElderTaskDto>> ListTasksAsync(CancellationToken cancellationToken)
    {
        EnsureElder();
        return [.. (await board.ListTasksAsync(onlyOpen: false, cancellationToken)).Select(ToDto)];
    }

    public async Task<IReadOnlyList<ElderTaskDto>> ListMyTasksAsync(CancellationToken cancellationToken)
    {
        EnsureElder();
        return [.. (await board.ListTasksAsync(onlyOpen: true, cancellationToken))
            .Where(t => t.Who.Everyone || t.Who.PersonIds.Contains(currentUser.PersonId))
            .Select(ToDto)];
    }

    public async Task<Guid> CreateTaskAsync(CreateElderTaskRequest request, CancellationToken cancellationToken)
    {
        EnsureElder();
        await EnsurePeopleExistAsync(cancellationToken, request.Who);
        var task = ElderTask.Create(request.Date, request.Who, request.Text, clock.Now);
        board.Add(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return task.Id;
    }

    public async Task UpdateTaskAsync(Guid id, UpdateElderTaskRequest request, CancellationToken cancellationToken)
    {
        EnsureElder();
        var task = await LoadTaskAsync(id, cancellationToken);
        await EnsurePeopleExistAsync(cancellationToken, request.Who);
        if (request.Date is { } date)
        {
            task.SetDate(date);
        }

        if (request.Who is not null)
        {
            task.SetWho(request.Who);
        }

        if (request.Text is not null)
        {
            task.SetText(request.Text);
        }

        if (request.Note is not null)
        {
            task.SetNote(request.Note);
        }

        if (request.Done is { } done)
        {
            task.SetDone(done);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteTaskAsync(Guid id, CancellationToken cancellationToken)
    {
        EnsureElder();
        board.Remove(await LoadTaskAsync(id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Starší a vikáři.</summary>
    internal static async Task<HashSet<Guid>> ElderIdsAsync(IPersonRepository people, CancellationToken cancellationToken) =>
        [
            .. (await people.ListByServiceCodeAsync(WellKnownServices.Elder, cancellationToken)).Select(p => p.Id),
            .. (await people.ListByServiceCodeAsync(WellKnownServices.Vicar, cancellationToken)).Select(p => p.Id),
        ];

    private static ElderAgendaItemDto ToDto(ElderAgendaItem i) =>
        new(i.Id, i.MeetingId, i.SortOrder, i.Topic, i.Who, i.Comment, i.Minutes, i.Done, i.Decision);

    private static ElderTaskDto ToDto(ElderTask t) => new(t.Id, t.Date, t.Who, t.Text, t.Note, t.Done);

    private void EnsureElder() => currentUser.EnsurePermission(Permissions.EldersNotes);

    private async Task EnsureDateIsFreeAsync(DateOnly date, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await board.MeetingExistsAsync(date, exceptId, cancellationToken))
        {
            throw new ConflictException(L.T("Setkání v tenhle den už existuje.", "There already is a meeting on this day."));
        }
    }

    /// <summary>Lidé jen z tohoto kostela (seznam osob je filtrovaný podle kostela).</summary>
    private async Task EnsurePeopleExistAsync(CancellationToken cancellationToken, params ElderWho?[] who)
    {
        foreach (var id in who.SelectMany(w => w?.PersonIds ?? []).Distinct())
        {
            if (!await people.ExistsAsync(id, cancellationToken))
            {
                throw new NotFoundException(L.T("Člověk", "Person"), id);
            }
        }
    }

    private async Task<IReadOnlyList<ElderAgendaItem>> LoadSiblingsAsync(Guid? meetingId, CancellationToken cancellationToken)
    {
        if (meetingId is not { } id)
        {
            return await board.ListItemsAsync(null, cancellationToken);
        }

        await LoadMeetingAsync(id, cancellationToken);
        return await board.ListItemsAsync([id], cancellationToken);
    }

    private async Task<ElderMeeting> LoadMeetingAsync(Guid id, CancellationToken cancellationToken) =>
        await board.GetMeetingAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Setkání", "Meeting"), id);

    private async Task<ElderAgendaItem> LoadItemAsync(Guid id, CancellationToken cancellationToken) =>
        await board.GetItemAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Bod", "Item"), id);

    private async Task<ElderCase> LoadCaseAsync(Guid id, CancellationToken cancellationToken) =>
        await board.GetCaseAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Záznam", "Entry"), id);

    private async Task<ElderTask> LoadTaskAsync(Guid id, CancellationToken cancellationToken) =>
        await board.GetTaskAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Úkol", "Task"), id);
}