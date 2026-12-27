using ChRM.Application.Abstractions;
using ChRM.Application.Admin;
using ChRM.Application.Common;
using ChRM.Application.Groups;
using ChRM.Application.Notes;
using ChRM.Application.People;
using ChRM.Application.ServiceTypes;
using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.Domain.Groups;
using ChRM.Domain.Notes;
using ChRM.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence.Repositories;

internal sealed class AttendanceRepository(ChrmDbContext db) : IAttendanceRepository
{
    public async Task<IReadOnlyList<AttendanceRecord>> GetForWeekAsync(Guid groupId, DateOnly weekStart, CancellationToken cancellationToken) =>
        await db.Attendance.Where(a => a.GroupId == groupId && a.WeekStart == weekStart).ToListAsync(cancellationToken);

    public void Add(AttendanceRecord record) => db.Attendance.Add(record);

    public async Task<IReadOnlyList<AttendanceEntryDto>> GetRangeAsync(Guid groupId, DateOnly fromWeek, DateOnly toWeek, CancellationToken cancellationToken) =>
        await db.Attendance.AsNoTracking()
            .Where(a => a.GroupId == groupId && a.WeekStart >= fromWeek && a.WeekStart <= toWeek)
            .Select(a => new AttendanceEntryDto(a.PersonId, a.WeekStart, a.Present))
            .ToListAsync(cancellationToken);
}

internal sealed class ServiceTypeRepository(ChrmDbContext db) : IServiceTypeRepository
{
    public Task<ServiceType?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.ServiceTypes.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<ServiceType?> GetByCodeAsync(string code, CancellationToken cancellationToken) =>
        db.ServiceTypes.FirstOrDefaultAsync(s => s.Code == code, cancellationToken);

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.ServiceTypes.AnyAsync(s => s.Code == code, cancellationToken);

    public void Add(ServiceType serviceType) => db.ServiceTypes.Add(serviceType);

    public async Task<IReadOnlyList<ServiceTypeDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken) =>
        await db.ServiceTypes.AsNoTracking()
            .Where(s => includeInactive || s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new ServiceTypeDto(
                s.Id,
                s.Code,
                s.Name,
                s.Description,
                s.IsActive,
                db.PersonServices.Count(ps => ps.ServiceTypeId == s.Id),
                s.Kind,
                s.Color))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TeamDto>> ListTeamsAsync(CancellationToken cancellationToken)
    {
        var types = await db.ServiceTypes.AsNoTracking().Where(s => s.IsActive).ToListAsync(cancellationToken);
        var people = await db.People.AsNoTracking()
            .Where(p => p.ArchivedAt == null)
            .SelectMany(p => p.Services, (p, s) => new { s.ServiceTypeId, p.Id, p.FirstName, p.LastName, p.Nickname, p.ShowNickname })
            .OrderBy(x => x.FirstName).ThenBy(x => x.LastName)
            .ToListAsync(cancellationToken);
        var byType = people.ToLookup(x => x.ServiceTypeId, x => new PersonRefDto(x.Id, x.FirstName, x.LastName, x.ShowNickname ? x.Nickname : null));

        // Role, které nejsou štítkem: u osoby uložené (Člen, Správce) a automatické (Nečlen, Služebník).
        var members = await db.People.AsNoTracking()
            .Where(p => p.ArchivedAt == null)
            .OrderBy(p => p.FirstName).ThenBy(p => p.LastName)
            .Select(p => new { p.Id, p.FirstName, p.LastName, p.Nickname, p.ShowNickname, p.HasAccess, p.Roles, Services = p.Services.Select(s => new { s.ServiceType.Code, s.ServiceType.Kind, s.ServiceType.IsActive }).ToList() })
            .ToListAsync(cancellationToken);
        var byRole = members
            .SelectMany(p => Roles.Of(p.Roles, p.Services.Where(s => s.IsActive).Select(s => (s.Code, s.Kind)))
                .Where(role => p.HasAccess || role == Roles.Serving)
                .Select(role => (Role: role, Person: new PersonRefDto(p.Id, p.FirstName, p.LastName, p.ShowNickname ? p.Nickname : null))))
            .ToLookup(x => x.Role, x => x.Person);

        TeamDto Role(string role, string name, string color) => new(null, role, name, ServiceKind.Role, color, [.. byRole[role]]);

        return
        [
            Role(Roles.NonMember, L.T("Nečlen", "Non-member"), "slate"),
            Role(Roles.Member, L.T("Člen", "Member"), "indigo"),
            Role(Roles.Serving, L.T("Služebník", "Servant"), "emerald"),
            Role(Roles.Admin, L.T("Správce", "Admin"), "rose"),
            .. types.Select(t => new TeamDto(t.Id, t.Code, t.Name, t.Kind, t.Color, [.. byType[t.Id]])),
        ];
    }
}

internal sealed class NoteRepository(ChrmDbContext db) : INoteRepository
{
    public Task<PersonNote?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Notes.FirstOrDefaultAsync(n => n.Id == id, cancellationToken);

    public void Add(PersonNote note) => db.Notes.Add(note);

    public void Remove(PersonNote note) => db.Notes.Remove(note);

    public async Task<IReadOnlyList<NoteDto>> ListAsync(Guid personId, CancellationToken cancellationToken) =>
        await db.Notes.AsNoTracking()
            .Where(n => n.PersonId == personId)
            .OrderByDescending(n => n.CreatedAt)
            .Join(db.People, n => n.AuthorPersonId, a => a.Id, (n, a) => new NoteDto(
                n.Id,
                n.PersonId,
                n.Text,
                new PersonRefDto(a.Id, a.FirstName, a.LastName, a.ShowNickname ? a.Nickname : null),
                n.CreatedAt,
                n.UpdatedAt,
                false))
            .ToListAsync(cancellationToken);
}

internal sealed class CareAssignmentRepository(ChrmDbContext db) : ICareAssignmentRepository
{
    public Task<CareAssignment?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.CareAssignments.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public void Add(CareAssignment assignment) => db.CareAssignments.Add(assignment);

    public Task<bool> IsActiveCaregiverAsync(Guid caregiverPersonId, Guid personId, CancellationToken cancellationToken) =>
        db.CareAssignments.AnyAsync(
            c => c.CaregiverPersonId == caregiverPersonId && c.PersonId == personId && c.EndedOn == null,
            cancellationToken);

    public async Task<IReadOnlyList<CareAssignmentDto>> ListForPersonAsync(Guid personId, CancellationToken cancellationToken) =>
        await db.CareAssignments.AsNoTracking()
            .Where(c => c.PersonId == personId)
            .OrderBy(c => c.EndedOn != null).ThenByDescending(c => c.AssignedOn)
            .Select(c => new CareAssignmentDto(
                c.Id,
                c.PersonId,
                new PersonRefDto(c.Caregiver.Id, c.Caregiver.FirstName, c.Caregiver.LastName, c.Caregiver.ShowNickname ? c.Caregiver.Nickname : null),
                c.AssignedOn,
                c.EndedOn))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PersonRefDto>> ListCaredPeopleAsync(Guid caregiverPersonId, CancellationToken cancellationToken) =>
        await db.CareAssignments.AsNoTracking()
            .Where(c => c.CaregiverPersonId == caregiverPersonId && c.EndedOn == null)
            .Join(db.People.Where(p => p.ArchivedAt == null), c => c.PersonId, p => p.Id, (c, p) => p)
            .OrderBy(p => p.FirstName).ThenBy(p => p.LastName)
            .Select(p => new PersonRefDto(p.Id, p.FirstName, p.LastName, p.ShowNickname ? p.Nickname : null))
            .ToListAsync(cancellationToken);
}

internal sealed class AuditLogRepository(ChrmDbContext db) : IAuditLog
{
    public void Add(AuditLogEntry entry) => db.AuditLog.Add(entry);

    public async Task<PagedResult<AuditEntryDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await db.AuditLog.CountAsync(cancellationToken);
        var items = await db.AuditLog.AsNoTracking()
            .OrderByDescending(a => a.OccurredAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditEntryDto(
                a.Id,
                a.OccurredAt,
                a.Action,
                db.People.Where(p => p.Id == a.ActorPersonId).Select(p => new PersonRefDto(p.Id, p.FirstName, p.LastName, null)).FirstOrDefault(),
                db.People.Where(p => p.Id == a.TargetPersonId).Select(p => new PersonRefDto(p.Id, p.FirstName, p.LastName, null)).FirstOrDefault(),
                a.Details))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditEntryDto>(items, page, pageSize, total);
    }
}
