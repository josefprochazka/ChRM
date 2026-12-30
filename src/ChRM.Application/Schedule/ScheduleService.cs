using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.Songs;
using ChRM.Domain.Schedule;
using ChRM.Domain.Songs;
using FluentValidation;

namespace ChRM.Application.Schedule;

public interface IScheduleService
{
    Task<ScheduleDto> GetAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken);

    Task<IReadOnlyList<ScheduleCandidateDto>> ListCandidatesAsync(CancellationToken cancellationToken);

    Task<ScheduleDayDto> UpdateCellAsync(UpdateCellRequest request, CancellationToken cancellationToken);

    /// <summary>Písně k výběru do buňky (bez vyřazených).</summary>
    Task<IReadOnlyList<ScheduleSongDto>> ListSongsAsync(CancellationToken cancellationToken);

    /// <summary>Zapíše písně jedné buňky. Ukládají se do zápisu písní, takže jsou hned i v modulu Písně.</summary>
    Task<ScheduleDayDto> UpdateSongsAsync(UpdateSongCellRequest request, CancellationToken cancellationToken);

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
/// Rozpis služeb: kdo kdy slouží. Plánuje hudebník nebo správce, každý člen vidí rozpis, své služby,
/// může se sám zapsat na volné místo (má-li k tomu službu), dát vědět „nemůžu“ a zapsat si, kdy nebude.
/// </summary>
internal sealed class ScheduleService(
    IScheduleRepository schedule,
    IPersonRepository people,
    ISongRepository songs,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<UpdateCellRequest> cellValidator,
    IValidator<UpdateSongCellRequest> songCellValidator,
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
            currentUser.HasPermission(Permissions.ScheduleSetup),
            await schedule.GetMyBandsAsync(currentUser.PersonId, cancellationToken),
            canEdit && currentUser.HasPermission(Permissions.BandsRead),
            await schedule.GetBandColumnIdAsync(cancellationToken));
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

    public async Task<IReadOnlyList<ScheduleSongDto>> ListSongsAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleEdit);
        var canSeeBans = currentUser.CanSeeSongBans();
        return [.. (await songs.ListAsync(cancellationToken)).Where(s => s.ArchivedAt is null).Select(s => new ScheduleSongDto(s.Id, s.Name, s.IsBanned && canSeeBans))];
    }

    public async Task<ScheduleDayDto> UpdateSongsAsync(UpdateSongCellRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleEdit);
        await songCellValidator.ValidateAndThrowAsync(request, cancellationToken);

        var column = await LoadColumnAsync(request.ColumnId, cancellationToken);
        if (column.SongSlot is not { } slot)
        {
            throw new DomainException(L.T("Do tohoto sloupce písně nepatří.", "This column does not hold songs."));
        }

        var desired = request.SongIds.Distinct().ToList();
        if (slot != ScheduleSongSlot.Rest && desired.Count > 1)
        {
            throw new DomainException(L.T("Do této buňky patří jen jedna píseň.", "Only one song belongs in this cell."));
        }

        var all = await songs.ListAsync(cancellationToken);
        if (desired.Cast<Guid?>().FirstOrDefault(id => all.All(s => s.Id != id)) is { } unknown)
        {
            throw new NotFoundException(L.T("Píseň", "Song"), unknown);
        }

        // Starší zápisy bez pořadí: nejdřív očíslovat, ať je jasné, která píseň patří do které buňky.
        var plays = SongPlay.InOrder(await songs.ListPlaysOnAsync(request.Date, cancellationToken));
        if (plays.Any(p => p.Position == 0))
        {
            for (var i = 0; i < plays.Count; i++)
            {
                plays[i].MoveTo(i + 1);
            }
        }

        // Písně, které v rozpisu zatím byly jen jako text (z tabulky), se zapíšou s ostatními – jinak by do Písní chyběly.
        var day = await schedule.GetDayAsync(request.Date, cancellationToken);
        if (day is not null)
        {
            var matcher = new SongTitleMatcher(all.Select(s => (s.Id, s.Name)));
            foreach (var other in (await schedule.GetColumnsAsync(cancellationToken)).Where(c => c.SongSlot is not null && c.SongSlot != slot))
            {
                var otherSlot = other.SongSlot!.Value;
                if (day.FindEntry(other.Id) is not { Text: { } text } entry || plays.Any(p => ScheduleSongSlots.Of(p.Position) == otherSlot))
                {
                    continue;
                }

                var parsed = matcher.ParseCell(text);
                if (parsed.Unknown.Count == 0 && parsed.SongIds.Count > 0
                    && (otherSlot == ScheduleSongSlot.Rest || parsed.SongIds.Count == 1)
                    && !parsed.SongIds.Any(id => plays.Any(p => p.SongId == id)))
                {
                    var converted = parsed.SongIds.Distinct().Select((id, i) => SongPlay.Create(id, request.Date, (int)otherSlot + i)).ToList();
                    songs.AddPlays(converted);
                    plays.AddRange(converted);
                    entry.SetText(null);
                }
            }

            day.FindEntry(column.Id)?.SetText(null);
        }

        if (plays.Any(p => ScheduleSongSlots.Of(p.Position) != slot && desired.Contains(p.SongId)))
        {
            throw new DomainException(L.T("Tahle píseň už ten den v jiném sloupci je.", "This song is already in another column that day."));
        }

        songs.RemovePlays(plays.Where(p => ScheduleSongSlots.Of(p.Position) == slot && !desired.Contains(p.SongId)));
        var added = new List<SongPlay>();
        for (var i = 0; i < desired.Count; i++)
        {
            var position = (int)slot + i;
            if (plays.FirstOrDefault(p => p.SongId == desired[i]) is { } play)
            {
                play.MoveTo(position);
            }
            else
            {
                added.Add(SongPlay.Create(desired[i], request.Date, position));
            }
        }

        songs.AddPlays(added);
        if (day is null)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        else
        {
            await SaveDayAsync(day, cancellationToken);
        }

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
            .Where(c => c.AllowSelfSignup && (c.ServiceTypeId is null || myServices.Any(id => id == c.ServiceTypeId || id == c.SecondServiceTypeId)))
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
                    if (cell is null || (cell.BandId is null && cell.People.All(p => p.Declined) && cell.People.All(p => p.Id != currentUser.PersonId)))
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

        if (!column.IsFor(await people.GetServiceTypeIdsAsync(currentUser.PersonId, cancellationToken)))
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
