using ChRM.Application.Abstractions;
using ChRM.Application.Admin;
using ChRM.Application.Common;
using ChRM.Application.People;
using ChRM.Domain.Access;
using ChRM.Domain.People;
using ChRM.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence.Repositories;

internal sealed class PersonRepository(ChrmDbContext db) : IPersonRepository
{
    public Task<Person?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.People.Include(p => p.Services).FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.People.AnyAsync(p => p.Id == id, cancellationToken);

    public Task<bool> EmailExistsAsync(string normalizedEmail, Guid? exceptPersonId, CancellationToken cancellationToken) =>
        db.People.AnyAsync(
            p => p.NormalizedEmail == normalizedEmail && (exceptPersonId == null || p.Id != exceptPersonId),
            cancellationToken);

    public Task<Person?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        db.People.FirstOrDefaultAsync(p => p.NormalizedEmail == normalizedEmail, cancellationToken);

    public Task<Person?> FindByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.People.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Person>> ListAllAsync(CancellationToken cancellationToken) =>
        await db.People.ToListAsync(cancellationToken);

    public void Add(Person person) => db.People.Add(person);

    public void SetOriginalVersion(Person person, uint version) =>
        db.Entry(person).Property(p => p.Version).OriginalValue = version;

    // Ukázka: projekce do DTO přímo v SQL (Select) – načte se jen to, co se vrací, a filtr práv je součástí dotazu.
    public async Task<PagedResult<PersonListItemDto>> SearchAsync(PersonFilter filter, bool includeContact, CancellationToken cancellationToken)
    {
        var query = db.People.AsNoTracking();

        if (!filter.IncludeArchived)
        {
            query = query.Where(p => p.ArchivedAt == null);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            foreach (var term in filter.Search.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                // Ukázka: porovnání v kolaci bez diakritiky → „sarka novak“ najde „Šárka Nováková“.
                // E-mail se porovnává přesně – hledá se v NormalizedEmail (velká písmena) vzorem převedeným na velká.
                var pattern = SearchPatterns.Contains(term);
                var emailPattern = pattern.ToUpperInvariant();
                query = query.Where(p =>
                    EF.Functions.Like(EF.Functions.Collate(p.FirstName, ChrmCollations.Search), pattern, SearchPatterns.Escape)
                    || EF.Functions.Like(EF.Functions.Collate(p.LastName, ChrmCollations.Search), pattern, SearchPatterns.Escape)
                    || (p.Nickname != null && EF.Functions.Like(EF.Functions.Collate(p.Nickname, ChrmCollations.Search), pattern, SearchPatterns.Escape))
                    || (includeContact && p.NormalizedEmail != null && EF.Functions.Like(p.NormalizedEmail, emailPattern, SearchPatterns.Escape)));
            }
        }

        if (filter.Membership is { } membership)
        {
            query = query.Where(p => p.MembershipStatus == membership);
        }

        if (filter.ServiceTypeId is { } serviceTypeId)
        {
            query = query.Where(p => p.Services.Any(s => s.ServiceTypeId == serviceTypeId));
        }

        if (filter.GroupId is { } groupId)
        {
            query = query.Where(p => db.GroupMemberships.Any(m => m.GroupId == groupId && m.PersonId == p.Id && m.LeftOn == null));
        }

        if (filter.HasAccess is { } hasAccess)
        {
            query = query.Where(p => p.HasAccess == hasAccess);
        }

        if (filter.FirstVisitFrom is { } firstVisitFrom)
        {
            query = query.Where(p => p.FirstVisitOn >= firstVisitFrom);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(p => p.FirstName).ThenBy(p => p.LastName)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(p => new PersonListItemDto(
                p.Id,
                p.FirstName,
                p.LastName,
                includeContact ? p.Email : null,
                includeContact ? p.Phone : null,
                p.MembershipStatus,
                includeContact ? p.FirstVisitOn : null,
                includeContact && p.HasAccess,
                includeContact && p.UserId != null,
                p.ArchivedAt != null,
                p.Services
                    .Where(s => s.ServiceType.IsActive)
                    .OrderBy(s => s.ServiceType.Name)
                    .Select(s => new ServiceTagDto(s.ServiceTypeId, s.ServiceType.Code, s.ServiceType.Name, s.ServiceType.Kind, s.ServiceType.Color))
                    .ToList(),
                p.Nickname))
            .ToListAsync(cancellationToken);

        return new PagedResult<PersonListItemDto>(items, filter.Page, filter.PageSize, total);
    }

    public async Task<PersonDetailDto?> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var person = await db.People.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new
            {
                p.Id,
                p.FirstName,
                p.LastName,
                p.Email,
                p.Phone,
                p.Nickname,
                p.MembershipStatus,
                p.FirstVisitOn,
                p.HasAccess,
                HasAccount = p.UserId != null,
                p.Roles,
                p.ArchivedAt,
                p.CreatedAt,
                p.Version,
                Services = p.Services
                    .OrderBy(s => s.ServiceType.Name)
                    .Select(s => new PersonServiceDto(s.ServiceTypeId, s.ServiceType.Code, s.ServiceType.Name, s.ServiceType.Kind, s.ServiceType.Color, s.AssignedOn))
                    .ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (person is null)
        {
            return null;
        }

        var memberships = await db.GroupMemberships.AsNoTracking()
            .Where(m => m.PersonId == id && m.LeftOn == null)
            .Join(db.Groups.Where(g => g.ArchivedAt == null), m => m.GroupId, g => g.Id, (m, g) => new { g.Id, g.Name, m.JoinedOn })
            .ToListAsync(cancellationToken);
        var ledGroups = await db.Groups.AsNoTracking()
            .Where(g => g.LeaderPersonId == id && g.ArchivedAt == null)
            .Select(g => new { g.Id, g.Name })
            .ToListAsync(cancellationToken);

        var groups = memberships
            .Select(m => new PersonGroupDto(m.Id, m.Name, ledGroups.Any(l => l.Id == m.Id), m.JoinedOn))
            .Concat(ledGroups.Where(l => memberships.All(m => m.Id != l.Id)).Select(l => new PersonGroupDto(l.Id, l.Name, true, null)))
            .OrderBy(g => g.Name, StringComparer.CurrentCulture)
            .ToList();

        var caregivers = await db.CareAssignments.AsNoTracking()
            .Where(c => c.PersonId == id && c.EndedOn == null)
            .Select(c => new PersonRefDto(c.Caregiver.Id, c.Caregiver.FirstName, c.Caregiver.LastName, c.Caregiver.ShowNickname ? c.Caregiver.Nickname : null))
            .ToListAsync(cancellationToken);

        return new PersonDetailDto(
            person.Id,
            person.FirstName,
            person.LastName,
            person.Email,
            person.Phone,
            person.MembershipStatus,
            person.FirstVisitOn,
            person.HasAccess,
            person.HasAccount,
            person.HasAccess ? Roles.Of(person.Roles, person.Services.Select(s => (s.Code, s.Kind))) : [],
            person.ArchivedAt != null,
            person.CreatedAt,
            person.Version.ToString(System.Globalization.CultureInfo.InvariantCulture),
            person.Services,
            groups,
            caregivers,
            person.Nickname);
    }

    public async Task<IReadOnlyList<PersonRefDto>> ListByServiceCodeAsync(string serviceCode, CancellationToken cancellationToken) =>
        await db.People.AsNoTracking()
            .Where(p => p.ArchivedAt == null && p.Services.Any(s => s.ServiceType.Code == serviceCode && s.ServiceType.IsActive))
            .OrderBy(p => p.FirstName).ThenBy(p => p.LastName)
            .Select(p => new PersonRefDto(p.Id, p.FirstName, p.LastName, p.ShowNickname ? p.Nickname : null))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> GetServiceCodesAsync(Guid personId, CancellationToken cancellationToken) =>
        await db.PersonServices.AsNoTracking()
            .Where(s => s.PersonId == personId && s.ServiceType.IsActive)
            .Select(s => s.ServiceType.Code)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ServiceTagDto>> ListTagsAsync(Guid personId, CancellationToken cancellationToken) =>
        await db.PersonServices.AsNoTracking()
            .Where(s => s.PersonId == personId && s.ServiceType.IsActive)
            .OrderBy(s => s.ServiceType.Name)
            .Select(s => new ServiceTagDto(s.ServiceTypeId, s.ServiceType.Code, s.ServiceType.Name, s.ServiceType.Kind, s.ServiceType.Color))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetServiceTypeIdsAsync(Guid personId, CancellationToken cancellationToken) =>
        await db.PersonServices.AsNoTracking()
            .Where(s => s.PersonId == personId && s.ServiceType.IsActive)
            .Select(s => s.ServiceTypeId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AdminPersonRow>> ListForAdminAsync(CancellationToken cancellationToken) =>
        await db.People.AsNoTracking()
            .OrderBy(p => p.ArchivedAt != null).ThenBy(p => p.FirstName).ThenBy(p => p.LastName)
            .Select(p => new AdminPersonRow(
                p.Id,
                p.FirstName,
                p.LastName,
                p.Email,
                p.MembershipStatus,
                p.HasAccess,
                p.UserId != null,
                p.Roles,
                p.ArchivedAt != null,
                p.Services
                    .Where(s => s.ServiceType.IsActive)
                    .Select(s => new ServiceTagDto(s.ServiceTypeId, s.ServiceType.Code, s.ServiceType.Name, s.ServiceType.Kind, s.ServiceType.Color))
                    .ToList(),
                p.Nickname,
                p.LastSeenAt))
            .ToListAsync(cancellationToken);

    public async Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken)
    {
        // Role jsou v DB jako JSON text → filtr až v paměti (lidí s přístupem v jednom kostele je málo).
        var roles = await db.People
            .Where(p => p.HasAccess && p.ArchivedAt == null)
            .Select(p => p.Roles)
            .ToListAsync(cancellationToken);
        return roles.Count(r => r.Contains(Roles.Admin));
    }
}
