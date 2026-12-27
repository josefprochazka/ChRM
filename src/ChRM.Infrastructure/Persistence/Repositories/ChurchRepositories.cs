using ChRM.Application.Abstractions;
using ChRM.Application.Churches;
using ChRM.Application.Schedule;
using ChRM.Domain.Organizations;
using ChRM.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence.Repositories;

internal sealed class OrganizationRepository(ChrmDbContext db, ITenantContext tenant) : IOrganizationRepository
{
    public async Task<Organization> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var id = tenant.OrganizationId ?? throw new InvalidOperationException("No current church.");
        return await db.Organizations.FirstAsync(o => o.Id == id, cancellationToken);
    }
}

internal sealed class RoleRequestRepository(ChrmDbContext db) : IRoleRequestRepository
{
    // Kdo mezitím přišel o přístup, na schválení nečeká.
    private IQueryable<Domain.People.RoleRequest> Pending => db.RoleRequests.Where(r =>
        r.Status == Domain.People.RoleRequestStatus.Pending && db.People.Any(p => p.Id == r.PersonId && p.HasAccess && p.ArchivedAt == null));

    public async Task<IReadOnlyList<Domain.People.RoleRequest>> ListPendingOfAsync(Guid personId, CancellationToken cancellationToken) =>
        await db.RoleRequests.Where(r => r.PersonId == personId && r.Status == Domain.People.RoleRequestStatus.Pending).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Domain.People.RoleRequest>> GetPendingAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken) =>
        await Pending.Where(r => ids.Contains(r.Id)).ToListAsync(cancellationToken);

    public Task<int> CountPendingAsync(CancellationToken cancellationToken) => Pending.CountAsync(cancellationToken);

    public async Task<IReadOnlyList<Application.RoleRequests.RoleRequestDto>> ListPendingAsync(CancellationToken cancellationToken)
    {
        var rows = await Pending.AsNoTracking()
            .Join(db.People, r => r.PersonId, p => p.Id, (r, p) => new { r.Id, r.PersonId, p.FirstName, p.LastName, r.Code, r.CreatedAt, p.Nickname })
            .OrderBy(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
        var types = await db.ServiceTypes.AsNoTracking().ToDictionaryAsync(s => s.Code, cancellationToken);
        return [.. rows.Select(r => types.TryGetValue(r.Code, out var type)
            ? new Application.RoleRequests.RoleRequestDto(r.Id, r.PersonId, r.FirstName, r.LastName, r.Code, type.Name, type.Color, r.CreatedAt, r.Nickname)
            : new Application.RoleRequests.RoleRequestDto(r.Id, r.PersonId, r.FirstName, r.LastName, r.Code, r.Code == Domain.Access.Roles.Admin ? L.T("Správce", "Admin") : L.T("Člen", "Member"), r.Code == Domain.Access.Roles.Admin ? "rose" : "indigo", r.CreatedAt, r.Nickname))];
    }

    public void Add(Domain.People.RoleRequest request) => db.RoleRequests.Add(request);

    public void Remove(Domain.People.RoleRequest request) => db.RoleRequests.Remove(request);
}

internal sealed class JoinRequestRepository(ChrmDbContext db) : IJoinRequestRepository
{
    public Task<JoinRequest?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.JoinRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<int> CountPendingAsync(CancellationToken cancellationToken) =>
        db.JoinRequests.CountAsync(r => r.Status == JoinRequestStatus.Pending, cancellationToken);

    public async Task<IReadOnlyList<JoinRequestDto>> ListPendingAsync(CancellationToken cancellationToken)
    {
        var requests = await db.JoinRequests.AsNoTracking()
            .Where(r => r.Status == JoinRequestStatus.Pending)
            .OrderBy(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
        if (requests.Count == 0)
        {
            return [];
        }

        // Návrh propojení: lidé bez účtu (třeba z rozpisu) se stejným e-mailem nebo jménem.
        var candidates = await db.People.AsNoTracking()
            .Where(p => p.UserId == null && p.ArchivedAt == null)
            .Select(p => new { p.Id, p.FirstName, p.LastName, p.NormalizedEmail })
            .ToListAsync(cancellationToken);

        return [.. requests.Select(r =>
        {
            // Žadatel sám vybral „to jsem já“ – má přednost, admin to jen potvrdí.
            var claimed = r.ClaimedPersonId is { } claimedId ? candidates.FirstOrDefault(c => c.Id == claimedId) : null;
            if (claimed is not null)
            {
                return new JoinRequestDto(r.Id, r.FirstName, r.LastName, r.Email, r.Message, r.CreatedAt,
                    new JoinRequestMatchDto(claimed.Id, claimed.FirstName, claimed.LastName, claimed.NormalizedEmail == Domain.People.Person.NormalizeEmail(r.Email), true));
            }

            var email = Domain.People.Person.NormalizeEmail(r.Email);
            var byEmail = candidates.FirstOrDefault(c => c.NormalizedEmail == email);
            var byName = byEmail ?? SingleOrNull(candidates.Where(c =>
                string.Equals(c.FirstName, r.FirstName, StringComparison.OrdinalIgnoreCase)
                && (c.LastName.Length == 0 || r.LastName.Length == 0
                    || string.Equals(c.LastName, r.LastName, StringComparison.OrdinalIgnoreCase)
                    || c.LastName.StartsWith(r.LastName[..1], StringComparison.OrdinalIgnoreCase))));
            var match = byName is null ? null : new JoinRequestMatchDto(byName.Id, byName.FirstName, byName.LastName, byEmail is not null);
            return new JoinRequestDto(r.Id, r.FirstName, r.LastName, r.Email, r.Message, r.CreatedAt, match);
        })];
    }

    private static T? SingleOrNull<T>(IEnumerable<T> items)
        where T : class
    {
        var list = items.Take(2).ToList();
        return list.Count == 1 ? list[0] : null;
    }
}

internal sealed class ScheduleRepository(ChrmDbContext db) : IScheduleRepository
{
    public async Task<IReadOnlyList<ScheduleColumnDto>> ListColumnsAsync(bool includeInactive, CancellationToken cancellationToken) =>
        await db.ScheduleColumns.AsNoTracking()
            .Where(c => includeInactive || c.IsActive)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new ScheduleColumnDto(
                c.Id,
                c.Name,
                c.Hint,
                c.Color,
                c.Kind,
                c.SortOrder,
                c.ServiceTypeId,
                db.ServiceTypes.Where(s => s.Id == c.ServiceTypeId).Select(s => s.Name).FirstOrDefault(),
                c.AllowSelfSignup,
                c.IsActive,
                db.ScheduleEntries.Count(e => e.ColumnId == c.Id),
                c.SongSlot,
                c.SecondServiceTypeId,
                db.ServiceTypes.Where(s => s.Id == c.SecondServiceTypeId).Select(s => s.Name).FirstOrDefault(),
                c.AllowOthers))
            .ToListAsync(cancellationToken);

    public Task<Domain.Schedule.ScheduleColumn?> GetColumnAsync(Guid id, CancellationToken cancellationToken) =>
        db.ScheduleColumns.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Domain.Schedule.ScheduleColumn>> GetColumnsAsync(CancellationToken cancellationToken) =>
        await db.ScheduleColumns.OrderBy(c => c.SortOrder).ToListAsync(cancellationToken);

    public void AddColumn(Domain.Schedule.ScheduleColumn column) => db.ScheduleColumns.Add(column);

    public async Task RemoveColumnAsync(Domain.Schedule.ScheduleColumn column, CancellationToken cancellationToken)
    {
        // Buňky a lidé v nich se smažou kaskádou v databázi; načtené (sledované) buňky odstraníme i z kontextu.
        var entries = await db.ScheduleEntries.Where(e => e.ColumnId == column.Id).ToListAsync(cancellationToken);
        db.ScheduleEntries.RemoveRange(entries);
        db.ScheduleColumns.Remove(column);
    }

    public Task<Domain.Schedule.ScheduleDay?> GetDayAsync(DateOnly date, CancellationToken cancellationToken) =>
        db.ScheduleDays
            .Include(d => d.Entries).ThenInclude(e => e.People)
            .AsSplitQuery()
            .FirstOrDefaultAsync(d => d.Date == date, cancellationToken);

    public async Task<IReadOnlyList<Domain.Schedule.ScheduleDay>> GetDaysAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        await db.ScheduleDays
            .Include(d => d.Entries).ThenInclude(e => e.People)
            .AsSplitQuery()
            .Where(d => d.Date >= from && d.Date <= to)
            .ToListAsync(cancellationToken);

    public void AddDay(Domain.Schedule.ScheduleDay day) => db.ScheduleDays.Add(day);

    public void RemoveDay(Domain.Schedule.ScheduleDay day) => db.ScheduleDays.Remove(day);

    public async Task<IReadOnlyList<ScheduleDayDto>> ListDaysAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var days = await db.ScheduleDays.AsNoTracking()
            .Where(d => d.Date >= from && d.Date <= to)
            .OrderBy(d => d.Date)
            .Select(d => new
            {
                d.Date,
                d.Title,
                d.Note,
                d.IsExtra,
                Cells = d.Entries.Select(e => new
                {
                    e.ColumnId,
                    e.Text,
                    People = e.People
                        .OrderBy(p => p.SortOrder)
                        .Select(p => new SchedulePersonDto(p.PersonId, p.Person.FirstName, p.Person.LastName, p.Person.Nickname, p.DeclinedAt != null, p.Person.ShowNickname ? p.Person.Nickname : null))
                        .ToList(),
                }).ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var result = days.Select(d => new ScheduleDayDto(
            d.Date,
            d.Title,
            d.Note,
            d.IsExtra,
            [.. d.Cells.Select(c => new ScheduleCellDto(c.ColumnId, c.Text, c.People))])).ToDictionary(d => d.Date);
        await FillSongsAsync(result, from, to, cancellationToken);
        await FillBandsAsync(result, from, to, cancellationToken);
        return [.. result.Values.OrderBy(d => d.Date)];
    }

    public Task<Guid?> GetBandColumnIdAsync(CancellationToken cancellationToken) =>
        BandColumns().OrderBy(c => c.SortOrder).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<BandTurnDto>> ListBandTurnsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var plan = await new BandRotationRepository(db).GetPlanAsync(cancellationToken);
        if (plan.Latest is null || await GetBandColumnIdAsync(cancellationToken) is not { } columnId)
        {
            return [];
        }

        // Co je v buňce napsané ručně, má přednost.
        var manual = (await db.ScheduleDays.AsNoTracking()
            .Where(d => d.Date >= from && d.Date <= to && d.Entries.Any(e => e.ColumnId == columnId && (e.Text != null || e.People.Count > 0)))
            .Select(d => d.Date)
            .ToListAsync(cancellationToken)).ToHashSet();
        var names = await db.Bands.AsNoTracking().ToDictionaryAsync(b => b.Id, b => b.Name, cancellationToken);
        return [.. plan.Between(from, to)
            .Where(turn => !manual.Contains(turn.Date))
            .Select(turn => new BandTurnDto(turn.Date, columnId, turn.Band.BandId, names.GetValueOrDefault(turn.Band.BandId, turn.Band.Name)))];
    }

    /// <summary>Do prázdných buněk doplní kapelu, na kterou neděle vychází podle střídání.</summary>
    private async Task FillBandsAsync(Dictionary<DateOnly, ScheduleDayDto> days, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var turns = await ListBandTurnsAsync(from, to, cancellationToken);
        if (turns.Count == 0)
        {
            return;
        }

        var leaders = (await (
                from member in db.BandMembers.AsNoTracking()
                join person in db.People on member.PersonId equals person.Id
                where member.IsLeader && person.ArchivedAt == null
                orderby person.FirstName, person.LastName
                select new { member.BandId, Person = new SchedulePersonDto(person.Id, person.FirstName, person.LastName, person.Nickname, false, person.ShowNickname ? person.Nickname : null) })
            .ToListAsync(cancellationToken)).ToLookup(x => x.BandId, x => x.Person);
        foreach (var turn in turns)
        {
            var day = days.GetValueOrDefault(turn.Date) ?? new ScheduleDayDto(turn.Date, null, null, false, []);
            var cell = new ScheduleCellDto(turn.ColumnId, turn.BandName, [.. leaders[turn.BandId]]) { BandId = turn.BandId };
            days[turn.Date] = day with { Cells = [.. day.Cells.Where(c => c.ColumnId != turn.ColumnId), cell] };
        }
    }

    public async Task<IReadOnlySet<DateOnly>> ListSongDatesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        (await db.SongPlays.AsNoTracking()
            .Where(p => p.PlayedOn >= from && p.PlayedOn <= to)
            .Select(p => p.PlayedOn)
            .Distinct()
            .ToListAsync(cancellationToken)).ToHashSet();

    /// <summary>
    /// Písně se zapisují jen jednou (SongPlay) a rozpis je odsud čte – tabulka a zápis písní se tak nemůžou rozejít.
    /// </summary>
    private async Task FillSongsAsync(Dictionary<DateOnly, ScheduleDayDto> days, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var columns = await db.ScheduleColumns.AsNoTracking()
            .Where(c => c.SongSlot != null)
            .Select(c => new { c.Id, c.SongSlot })
            .ToListAsync(cancellationToken);
        if (columns.Count == 0)
        {
            return;
        }

        var plays = await (
                from play in db.SongPlays.AsNoTracking()
                join song in db.Songs on play.SongId equals song.Id
                where play.PlayedOn >= @from && play.PlayedOn <= to
                select new { play.PlayedOn, play.Position, play.Id, play.SongId, song.Name })
            .ToListAsync(cancellationToken);

        foreach (var group in plays.GroupBy(p => p.PlayedOn))
        {
            // Zápisy bez známého pořadí (0) až na konec a očíslovat; jinak určuje sloupec přímo pořadí písně.
            var ordered = group.OrderBy(p => p.Position == 0 ? int.MaxValue : p.Position).ThenBy(p => p.Id).ToList();
            var numbered = ordered.Any(p => p.Position == 0);
            var bySlot = ordered.ToLookup(
                p => Domain.Schedule.ScheduleSongSlots.Of(numbered ? ordered.IndexOf(p) + 1 : p.Position), p => new ScheduleSongDto(p.SongId, p.Name));

            // Sloupec, pro který zápis není, si nechá svůj text (plán přenesený z tabulky).
            var cells = columns.Where(c => bySlot.Contains(c.SongSlot!.Value)).Select(c =>
            {
                var cellSongs = bySlot[c.SongSlot!.Value].ToList();
                return new ScheduleCellDto(c.Id, string.Join(", ", cellSongs.Select(s => s.Name)), []) { FromSongs = true, Songs = cellSongs };
            }).ToList();

            var day = days.GetValueOrDefault(group.Key) ?? new ScheduleDayDto(group.Key, null, null, false, []);
            days[group.Key] = day with { Cells = [.. day.Cells.Where(c => cells.All(s => s.ColumnId != c.ColumnId)), .. cells] };
        }
    }

    public async Task<IReadOnlyList<MyDutyDto>> ListDutiesAsync(Guid personId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var rows = await (
                from entryPerson in db.ScheduleEntryPeople.AsNoTracking()
                join entry in db.ScheduleEntries on entryPerson.EntryId equals entry.Id
                join day in db.ScheduleDays on entry.DayId equals day.Id
                join column in db.ScheduleColumns on entry.ColumnId equals column.Id
                where entryPerson.PersonId == personId && day.Date >= @from && day.Date <= to && column.IsActive
                orderby day.Date, column.SortOrder
                select new
                {
                    day.Date,
                    day.Title,
                    column.Id,
                    column.Name,
                    column.Color,
                    column.AllowSelfSignup,
                    entry.Text,
                    Declined = entryPerson.DeclinedAt != null,
                    With = entry.People
                        .Where(p => p.PersonId != personId)
                        .OrderBy(p => p.SortOrder)
                        .Select(p => new Application.People.PersonRefDto(p.PersonId, p.Person.FirstName, p.Person.LastName, p.Person.ShowNickname ? p.Person.Nickname : null))
                        .ToList(),
                })
            .ToListAsync(cancellationToken);

        // Do rozpisu se píše jen vedoucí kapely, ale slouží celá kapela.
        var bandDuties = await ListBandDutiesAsync(personId, from, to, cancellationToken);
        var own = rows.Select(r => new MyDutyDto(r.Date, r.Title, r.Id, r.Name, r.Color, r.Text, r.Declined, r.AllowSelfSignup, r.With)).ToList();
        return [.. own
            .Concat(bandDuties.Where(b => own.TrueForAll(o => o.Date != b.Date || o.ColumnId != b.ColumnId)))
            .OrderBy(d => d.Date)];
    }

    public async Task<MyBandsDto> GetMyBandsAsync(Guid personId, CancellationToken cancellationToken)
    {
        var bands = await ListMyBandsAsync(personId, cancellationToken);
        return bands.Count == 0
            ? new MyBandsDto([], [], [])
            : new MyBandsDto(await BandColumns().Select(c => c.Id).ToListAsync(cancellationToken), [.. bands.SelectMany(LeadersOf).Distinct()], [.. bands.Select(b => b.Id)]);
    }

    /// <summary>Sloupce, kam se píše vedoucí kapely – poznají se podle štítku Vedoucí kapely.</summary>
    private IQueryable<Domain.Schedule.ScheduleColumn> BandColumns() =>
        db.ScheduleColumns.AsNoTracking().Where(c =>
            c.IsActive
            && c.Kind == Domain.Schedule.ScheduleColumnKind.People
            && db.ServiceTypes.Any(s => s.Id == c.ServiceTypeId && s.Code == Domain.Services.WellKnownServices.BandLeader));

    private async Task<List<Domain.Bands.Band>> ListMyBandsAsync(Guid personId, CancellationToken cancellationToken) =>
        await db.Bands.AsNoTracking()
            .Include(b => b.Members)
            .Where(b => b.Members.Any(m => m.PersonId == personId))
            .OrderBy(b => b.Name)
            .ToListAsync(cancellationToken);

    /// <summary>Kdo kapelu v rozpisu zastupuje: vedoucí, a dokud žádný určený není, kdokoli z ní.</summary>
    private static IEnumerable<Guid> LeadersOf(Domain.Bands.Band band) =>
        band.Members.Where(m => m.IsLeader || band.Members.All(x => !x.IsLeader)).Select(m => m.PersonId);

    private async Task<IReadOnlyList<MyDutyDto>> ListBandDutiesAsync(Guid personId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var bands = await ListMyBandsAsync(personId, cancellationToken);
        if (bands.Count == 0)
        {
            return [];
        }

        var memberIds = bands.SelectMany(b => b.Members).Select(m => m.PersonId).Distinct().ToList();
        var names = await db.People.AsNoTracking()
            .Where(p => memberIds.Contains(p.Id) && p.ArchivedAt == null)
            .Select(p => new Application.People.PersonRefDto(p.Id, p.FirstName, p.LastName, p.ShowNickname ? p.Nickname : null))
            .ToDictionaryAsync(p => p.Id, cancellationToken);
        var rows = await (
                from entryPerson in db.ScheduleEntryPeople.AsNoTracking()
                join entry in db.ScheduleEntries on entryPerson.EntryId equals entry.Id
                join day in db.ScheduleDays on entry.DayId equals day.Id
                join column in BandColumns() on entry.ColumnId equals column.Id
                where memberIds.Contains(entryPerson.PersonId) && entryPerson.DeclinedAt == null && day.Date >= @from && day.Date <= to
                orderby day.Date, column.SortOrder
                select new { day.Date, day.Title, column.Id, column.Name, column.Color, entry.Text, entryPerson.PersonId })
            .ToListAsync(cancellationToken);

        var duties = new Dictionary<(DateOnly, Guid), MyDutyDto>();
        foreach (var row in rows)
        {
            if (bands.Find(b => LeadersOf(b).Contains(row.PersonId)) is not { } band)
            {
                continue;
            }

            // Nejdřív ten, kdo je v rozpisu, pak zbytek kapely.
            var with = band.Members.Select(m => m.PersonId)
                .Where(id => id != personId && names.ContainsKey(id))
                .OrderByDescending(id => id == row.PersonId)
                .Select(id => names[id]);
            duties.TryAdd((row.Date, row.Id), new MyDutyDto(row.Date, row.Title, row.Id, row.Name, row.Color, row.Text, false, false, [.. with], band.Name));
        }

        // Neděle, které na moji kapelu vycházejí podle střídání.
        var turns = (await ListBandTurnsAsync(from, to, cancellationToken)).Where(t => bands.Exists(b => b.Id == t.BandId)).ToList();
        if (turns.Count > 0)
        {
            var column = await db.ScheduleColumns.AsNoTracking().FirstAsync(c => c.Id == turns[0].ColumnId, cancellationToken);
            var titles = await db.ScheduleDays.AsNoTracking()
                .Where(d => d.Date >= from && d.Date <= to && d.Title != null)
                .ToDictionaryAsync(d => d.Date, d => d.Title, cancellationToken);
            foreach (var turn in turns)
            {
                var band = bands.First(b => b.Id == turn.BandId);
                var with = band.Members.OrderByDescending(m => m.IsLeader)
                    .Where(m => m.PersonId != personId && names.ContainsKey(m.PersonId))
                    .Select(m => names[m.PersonId]);
                duties.TryAdd(
                    (turn.Date, column.Id),
                    new MyDutyDto(turn.Date, titles.GetValueOrDefault(turn.Date), column.Id, column.Name, column.Color, null, false, false, [.. with], band.Name));
            }
        }

        return [.. duties.Values];
    }

    public async Task<IReadOnlyList<ScheduleCandidateDto>> ListCandidatesAsync(CancellationToken cancellationToken) =>
        await db.People.AsNoTracking()
            .Where(p => p.ArchivedAt == null)
            .OrderBy(p => p.FirstName).ThenBy(p => p.LastName)
            .Select(p => new ScheduleCandidateDto(
                p.Id,
                p.FirstName,
                p.LastName,
                p.Services.Where(s => s.ServiceType.IsActive).Select(s => s.ServiceTypeId).ToList(),
                p.HasAccess,
                p.Nickname))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<UnavailabilityDto>> ListUnavailabilityAsync(DateOnly from, DateOnly to, Guid? personId, CancellationToken cancellationToken) =>
        await db.Unavailability.AsNoTracking()
            .Where(u => u.Date >= from && u.Date <= to && (personId == null || u.PersonId == personId))
            .OrderBy(u => u.Date)
            .Select(u => new UnavailabilityDto(u.PersonId, u.Date, u.Note))
            .ToListAsync(cancellationToken);

    public Task<Domain.Schedule.Unavailability?> GetUnavailabilityAsync(Guid personId, DateOnly date, CancellationToken cancellationToken) =>
        db.Unavailability.FirstOrDefaultAsync(u => u.PersonId == personId && u.Date == date, cancellationToken);

    public void AddUnavailability(Domain.Schedule.Unavailability unavailability) => db.Unavailability.Add(unavailability);

    public void RemoveUnavailability(Domain.Schedule.Unavailability unavailability) => db.Unavailability.Remove(unavailability);
}
