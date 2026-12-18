using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Domain.Common;
using ChRM.Domain.Groups;
using FluentValidation;

namespace ChRM.Application.Groups;

public interface IAttendanceService
{
    Task<WeekAttendanceDto> GetWeekAsync(Guid groupId, DateOnly week, CancellationToken cancellationToken);

    Task<WeekAttendanceDto> SaveWeekAsync(Guid groupId, SaveAttendanceRequest request, CancellationToken cancellationToken);

    Task<AttendanceOverviewDto> GetOverviewAsync(Guid groupId, DateOnly? fromWeek, DateOnly? toWeek, CancellationToken cancellationToken);
}

/// <summary>Docházku zadává a prohlíží jen vedoucí dané skupinky (a admin).</summary>
internal sealed class AttendanceService(
    IGroupRepository groups,
    IAttendanceRepository attendance,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<SaveAttendanceRequest> saveValidator) : IAttendanceService
{
    private const int DefaultOverviewWeeks = 12;
    private const int MaxOverviewWeeks = 53;

    public async Task<WeekAttendanceDto> GetWeekAsync(Guid groupId, DateOnly week, CancellationToken cancellationToken)
    {
        await EnsureCanLeadAsync(groupId, cancellationToken);

        var weekStart = AttendanceRecord.WeekStartOf(week);
        var members = await groups.GetActiveMembersAsync(groupId, cancellationToken);
        var records = (await attendance.GetForWeekAsync(groupId, weekStart, cancellationToken))
            .ToDictionary(r => r.PersonId, r => r.Present);

        var rows = members
            .Select(m => new WeekAttendanceRowDto(m.Id, m.FirstName, m.LastName, records.TryGetValue(m.Id, out var present) ? present : null))
            .ToList();

        return new WeekAttendanceDto(groupId, weekStart, rows);
    }

    public async Task<WeekAttendanceDto> SaveWeekAsync(Guid groupId, SaveAttendanceRequest request, CancellationToken cancellationToken)
    {
        await saveValidator.ValidateAndThrowAsync(request, cancellationToken);
        await EnsureCanLeadAsync(groupId, cancellationToken);

        var weekStart = AttendanceRecord.WeekStartOf(request.Week);
        if (weekStart > AttendanceRecord.WeekStartOf(clock.Today))
        {
            throw new DomainException(L.T("Docházku nelze zapsat do budoucnosti.", "Attendance cannot be recorded for the future."));
        }

        var memberIds = (await groups.GetActiveMembersAsync(groupId, cancellationToken)).Select(m => m.Id).ToHashSet();
        var existing = (await attendance.GetForWeekAsync(groupId, weekStart, cancellationToken)).ToDictionary(r => r.PersonId);

        foreach (var entry in request.Entries)
        {
            // Opravit lze i záznam člověka, který mezitím ze skupinky odešel; nový jen u aktuálních členů.
            if (existing.TryGetValue(entry.PersonId, out var record))
            {
                record.Change(entry.Present, currentUser.PersonId, clock.Now);
            }
            else if (memberIds.Contains(entry.PersonId))
            {
                attendance.Add(AttendanceRecord.Create(groupId, entry.PersonId, weekStart, entry.Present, currentUser.PersonId, clock.Now));
            }
            else
            {
                throw new DomainException(L.T("Docházku lze zapsat jen členům skupinky.", "Attendance can only be recorded for group members."));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetWeekAsync(groupId, weekStart, cancellationToken);
    }

    public async Task<AttendanceOverviewDto> GetOverviewAsync(Guid groupId, DateOnly? fromWeek, DateOnly? toWeek, CancellationToken cancellationToken)
    {
        await EnsureCanLeadAsync(groupId, cancellationToken);

        var lastWeek = AttendanceRecord.WeekStartOf(toWeek ?? clock.Today);
        var firstWeek = AttendanceRecord.WeekStartOf(fromWeek ?? lastWeek.AddDays(-7 * (DefaultOverviewWeeks - 1)));
        if (firstWeek > lastWeek)
        {
            throw new DomainException(L.T("Začátek období je po jeho konci.", "The start of the period is after its end."));
        }

        var weeks = Enumerable.Range(0, ((lastWeek.DayNumber - firstWeek.DayNumber) / 7) + 1)
            .Select(i => firstWeek.AddDays(7 * i))
            .ToList();
        if (weeks.Count > MaxOverviewWeeks)
        {
            throw new DomainException(L.T($"Přehled může mít nejvýše {MaxOverviewWeeks} týdnů.", $"The overview can have at most {MaxOverviewWeeks} weeks."));
        }

        var entries = await attendance.GetRangeAsync(groupId, firstWeek, lastWeek, cancellationToken);
        var members = await groups.GetActiveMembersAsync(groupId, cancellationToken);
        var byPerson = entries.ToLookup(e => e.PersonId);

        var rows = members
            .Select(member =>
            {
                var marks = byPerson[member.Id].ToDictionary(e => e.WeekStart, e => e.Present);
                var weekMarks = weeks.Select(w => marks.TryGetValue(w, out var present) ? present : (bool?)null).ToList();
                return new AttendancePersonRowDto(member.Id, member.FirstName, member.LastName, weekMarks, weekMarks.Count(m => m == true));
            })
            .ToList();

        return new AttendanceOverviewDto(groupId, weeks, rows);
    }

    private async Task EnsureCanLeadAsync(Guid groupId, CancellationToken cancellationToken)
    {
        var access = await groups.GetAccessInfoAsync(groupId, cancellationToken)
            ?? throw new NotFoundException(L.T("Skupinka", "Group"), groupId);
        if (!GroupAccess.CanLead(currentUser, access))
        {
            throw new ForbiddenAccessException(L.T("Docházku vidí a zadává jen vedoucí skupinky nebo admin.", "Only the group leader or an admin can see and record attendance."));
        }
    }
}
