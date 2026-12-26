using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Schedule;
using FluentValidation;

namespace ChRM.Application.Schedule;

public interface IScheduleService
{
    Task<ScheduleDto> GetAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken);

    Task<IReadOnlyList<ScheduleCandidateDto>> ListCandidatesAsync(CancellationToken cancellationToken);

    Task<ScheduleDayDto> UpdateCellAsync(UpdateCellRequest request, CancellationToken cancellationToken);

    Task<ScheduleDayDto> UpdateDayAsync(UpdateDayRequest request, CancellationToken cancellationToken);

    Task<ScheduleDayDto> AddDayAsync(AddDayRequest request, CancellationToken cancellationToken);

    Task RemoveDayAsync(DateOnly date, CancellationToken cancellationToken);

    Task<MyScheduleDto> GetMineAsync(CancellationToken cancellationToken);

    Task SignUpAsync(SelfCellRequest request, CancellationToken cancellationToken);

    Task WithdrawAsync(SelfCellRequest request, CancellationToken cancellationToken);

    Task DeclineAsync(DeclineRequest request, CancellationToken cancellationToken);

    Task SetUnavailableAsync(SetUnavailableRequest request, CancellationToken cancellationToken);

    Task<CalendarTokenDto> GetCalendarTokenAsync(bool reset, CancellationToken cancellationToken);
}

/// <summary>
/// Rozpis služeb: kdo kdy slouží. Plánuje vedoucí nebo admin, každý člen vidí rozpis, své služby,
/// může se sám zapsat na volné místo (má-li k tomu službu), dát vědět „nemůžu“ a zapsat si, kdy nebude.
/// </summary>
internal sealed class ScheduleService(
    IScheduleRepository schedule,
    IPersonRepository people,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<UpdateCellRequest> cellValidator,
    IValidator<UpdateDayRequest> dayValidator,
    IValidator<SetUnavailableRequest> unavailableValidator) : IScheduleService
{
    private const int MaxRangeDays = 400;
    private const int MyScheduleWeeks = 12;
    private const int OpenSlotWeeks = 8;

    public async Task<ScheduleDto> GetAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleRead);

        // Výchozí pohled: minulá neděle a dalších ~3 měsíce.
        var start = from ?? LastSunday(clock.Today).AddDays(-7);
        var end = to ?? start.AddDays(7 * 16);
        if (end < start || end.DayNumber - start.DayNumber > MaxRangeDays)
        {
            throw new DomainException(L.T($"Období může mít nejvýš {MaxRangeDays} dní.", $"The period can have at most {MaxRangeDays} days."));
        }

        var canEdit = currentUser.HasPermission(Permissions.ScheduleEdit);
        var columns = await schedule.ListColumnsAsync(includeInactive: false, cancellationToken);
        var stored = await schedule.ListDaysAsync(start, end, cancellationToken);
        var unavailability = await schedule.ListUnavailabilityAsync(start, end, canEdit ? null : currentUser.PersonId, cancellationToken);

        return new ScheduleDto(
            start,
            end,
            columns,
            MergeWithSundays(stored, start, end),
            unavailability,
            canEdit,
            currentUser.HasPermission(Permissions.ScheduleSetup));
    }

    public Task<IReadOnlyList<ScheduleCandidateDto>> ListCandidatesAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleEdit);
        return schedule.ListCandidatesAsync(cancellationToken);
    }

    public async Task<ScheduleDayDto> UpdateCellAsync(UpdateCellRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleEdit);
        await cellValidator.ValidateAndThrowAsync(request, cancellationToken);

        var column = await LoadColumnAsync(request.ColumnId, cancellationToken);
        if (column.SongSlot is not null
            && (await schedule.ListSongDatesAsync(request.Date, request.Date, cancellationToken)).Count > 0)
        {
            throw new DomainException(L.T(
                "Písně tohoto dne jsou zapsané v Písních – uprav je tam, rozpis se změní sám.",
                "Songs for this day are recorded in Songs – change them there and the rota follows."));
        }

        var personIds = column.Kind == ScheduleColumnKind.People ? request.PersonIds ?? [] : [];
        foreach (var personId in personIds.Distinct())
        {
            if (!await people.ExistsAsync(personId, cancellationToken))
            {
                throw new NotFoundException(L.T("Člověk", "Person"), personId);
            }
        }

        var day = await GetOrCreateDayAsync(request.Date, cancellationToken);
        var entry = day.GetOrAddEntry(column.Id);
        entry.SetPeople(personIds);
        entry.SetText(request.Text);
        await SaveDayAsync(day, cancellationToken);

        return await GetDayDtoAsync(request.Date, cancellationToken);
    }

    public async Task<ScheduleDayDto> UpdateDayAsync(UpdateDayRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleEdit);
        await dayValidator.ValidateAndThrowAsync(request, cancellationToken);

        var day = await GetOrCreateDayAsync(request.Date, cancellationToken);
        day.SetInfo(request.Title, request.Note);
        await SaveDayAsync(day, cancellationToken);
        return await GetDayDtoAsync(request.Date, cancellationToken);
    }

    public async Task<ScheduleDayDto> AddDayAsync(AddDayRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleEdit);
        if (await schedule.GetDayAsync(request.Date, cancellationToken) is null)
        {
            var day = ScheduleDay.Create(request.Date, isExtra: true);
            day.SetInfo(request.Title, null);
            schedule.AddDay(day);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await GetDayDtoAsync(request.Date, cancellationToken);
    }

    public async Task RemoveDayAsync(DateOnly date, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleEdit);
        if (await schedule.GetDayAsync(date, cancellationToken) is { } day)
        {
            schedule.RemoveDay(day);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<MyScheduleDto> GetMineAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleRead);
        var today = clock.Today;
        var to = today.AddDays(7 * MyScheduleWeeks);

        var duties = await schedule.ListDutiesAsync(currentUser.PersonId, today, to, cancellationToken);
        var unavailable = await schedule.ListUnavailabilityAsync(today, to, currentUser.PersonId, cancellationToken);
        var sundays = Sundays(today, to).ToList();

        // Volná místa: sloupce se samopřihlášením, ke kterým má člověk službu, a v nichž zatím nikdo neslouží.
        var myServices = await people.GetServiceTypeIdsAsync(currentUser.PersonId, cancellationToken);
        var columns = (await schedule.ListColumnsAsync(includeInactive: false, cancellationToken))
            .Where(c => c.AllowSelfSignup && (c.ServiceTypeId is null || myServices.Contains(c.ServiceTypeId.Value)))
            .ToList();
        var openSlots = new List<OpenSlotDto>();
        if (columns.Count > 0)
        {
            var slotEnd = today.AddDays(7 * OpenSlotWeeks);
            var days = MergeWithSundays(await schedule.ListDaysAsync(today, slotEnd, cancellationToken), today, slotEnd);
            var unavailableDates = unavailable.Select(u => u.Date).ToHashSet();
            foreach (var day in days.Where(d => !unavailableDates.Contains(d.Date)))
            {
                foreach (var column in columns)
                {
                    var cell = day.Cells.FirstOrDefault(c => c.ColumnId == column.Id);
                    if (cell is null || (cell.People.All(p => p.Declined) && cell.People.All(p => p.Id != currentUser.PersonId)))
                    {
                        openSlots.Add(new OpenSlotDto(day.Date, column.Id, column.Name, column.Color));
                    }
                }
            }
        }

        return new MyScheduleDto(duties, [.. unavailable.Select(u => u.Date)], sundays, openSlots);
    }

    public async Task SignUpAsync(SelfCellRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleRead);
        var column = await LoadColumnAsync(request.ColumnId, cancellationToken);
        await EnsureCanSelfSignUpAsync(column, request.Date, cancellationToken);

        var day = await GetOrCreateDayAsync(request.Date, cancellationToken);
        day.GetOrAddEntry(column.Id).SignUp(currentUser.PersonId);
        await SaveDayAsync(day, cancellationToken);
    }

    public async Task WithdrawAsync(SelfCellRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleRead);
        var column = await LoadColumnAsync(request.ColumnId, cancellationToken);
        await EnsureCanSelfSignUpAsync(column, request.Date, cancellationToken);

        if (await schedule.GetDayAsync(request.Date, cancellationToken) is { } day && day.FindEntry(column.Id) is { } entry)
        {
            entry.Withdraw(currentUser.PersonId);
            await SaveDayAsync(day, cancellationToken);
        }
    }

    public async Task DeclineAsync(DeclineRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleRead);
        var entry = (await schedule.GetDayAsync(request.Date, cancellationToken))?.FindEntry(request.ColumnId)
            ?? throw new DomainException(L.T("V této službě nejsi zapsaný.", "You are not on this duty."));
        entry.SetDeclined(currentUser.PersonId, request.Declined, clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task SetUnavailableAsync(SetUnavailableRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleRead);
        await unavailableValidator.ValidateAndThrowAsync(request, cancellationToken);

        var existing = await schedule.GetUnavailabilityAsync(currentUser.PersonId, request.Date, cancellationToken);
        if (request.Unavailable && existing is null)
        {
            schedule.AddUnavailability(Unavailability.Create(currentUser.PersonId, request.Date, request.Note));
        }
        else if (request.Unavailable)
        {
            existing!.SetNote(request.Note);
        }
        else if (existing is not null)
        {
            schedule.RemoveUnavailability(existing);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<CalendarTokenDto> GetCalendarTokenAsync(bool reset, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleRead);
        var person = await people.GetAsync(currentUser.PersonId, cancellationToken)
            ?? throw new NotFoundException(L.T("Člověk", "Person"), currentUser.PersonId);
        var token = reset ? person.ResetCalendarToken() : person.EnsureCalendarToken();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new CalendarTokenDto(token);
    }

    /// <summary>Doplní prázdné neděle, které v databázi ještě nejsou, a seřadí dny podle data.</summary>
    internal static IReadOnlyList<ScheduleDayDto> MergeWithSundays(IReadOnlyList<ScheduleDayDto> stored, DateOnly from, DateOnly to)
    {
        var byDate = stored.ToDictionary(d => d.Date);
        foreach (var sunday in Sundays(from, to).Where(s => !byDate.ContainsKey(s)))
        {
            byDate[sunday] = new ScheduleDayDto(sunday, null, null, false, []);
        }

        return [.. byDate.Values.OrderBy(d => d.Date)];
    }

    internal static IEnumerable<DateOnly> Sundays(DateOnly from, DateOnly to)
    {
        var sunday = from.AddDays(((int)DayOfWeek.Sunday - (int)from.DayOfWeek + 7) % 7);
        for (; sunday <= to; sunday = sunday.AddDays(7))
        {
            yield return sunday;
        }
    }

    internal static DateOnly LastSunday(DateOnly date) => date.AddDays(-(int)date.DayOfWeek);

    private async Task EnsureCanSelfSignUpAsync(ScheduleColumn column, DateOnly date, CancellationToken cancellationToken)
    {
        if (!column.AllowSelfSignup)
        {
            throw new ForbiddenAccessException(L.T(
                "Do této služby se nejde zapisovat samostatně – domluv se s tím, kdo rozpis plánuje.",
                "You cannot sign up for this duty yourself – talk to whoever plans the rota."));
        }

        if (date < clock.Today)
        {
            throw new DomainException(L.T("Tento den už proběhl.", "This day is already over."));
        }

        if (column.ServiceTypeId is { } serviceTypeId
            && !(await people.GetServiceTypeIdsAsync(currentUser.PersonId, cancellationToken)).Contains(serviceTypeId))
        {
            throw new ForbiddenAccessException(L.T(
                "Do této služby se můžou zapsat jen lidé, kteří ji mají přidělenou.",
                "Only people who have this service assigned can sign up."));
        }
    }

    private async Task<ScheduleColumn> LoadColumnAsync(Guid id, CancellationToken cancellationToken)
    {
        var column = await schedule.GetColumnAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Sloupec", "Column"), id);
        return column.IsActive ? column : throw new DomainException(L.T("Sloupec je skrytý.", "The column is hidden."));
    }

    private async Task<ScheduleDay> GetOrCreateDayAsync(DateOnly date, CancellationToken cancellationToken)
    {
        if (await schedule.GetDayAsync(date, cancellationToken) is { } existing)
        {
            return existing;
        }

        var day = ScheduleDay.Create(date, isExtra: false);
        schedule.AddDay(day);
        return day;
    }

    /// <summary>Uloží den; prázdné buňky a prázdné neděle se smažou, ať databáze neroste zbytečně.</summary>
    private async Task SaveDayAsync(ScheduleDay day, CancellationToken cancellationToken)
    {
        foreach (var empty in day.Entries.Where(e => e.IsEmpty).ToList())
        {
            day.RemoveEntry(empty);
        }

        if (day.Entries.Count == 0 && !day.IsExtra && day.Title is null && day.Note is null)
        {
            schedule.RemoveDay(day);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<ScheduleDayDto> GetDayDtoAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var days = await schedule.ListDaysAsync(date, date, cancellationToken);
        return days.Count > 0 ? days[0] : new ScheduleDayDto(date, null, null, false, []);
    }
}
