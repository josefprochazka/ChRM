using ChRM.Application.Abstractions;
using ChRM.Application.Groups;
using ChRM.Application.People;
using ChRM.Domain.Groups;
using ChRM.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence.Repositories;

internal sealed class GroupRepository(ChrmDbContext db) : IGroupRepository
{
    public Task<SmallGroup?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Groups.Include(g => g.Memberships).FirstOrDefaultAsync(g => g.Id == id, cancellationToken);

    public void Add(SmallGroup group) => db.Groups.Add(group);

    public async Task<IReadOnlyList<GroupListItemDto>> ListAsync(GroupFilter filter, CancellationToken cancellationToken)
    {
        var query = db.Groups.AsNoTracking();
        if (!filter.IncludeArchived)
        {
            query = query.Where(g => g.ArchivedAt == null);
        }

        if (filter.LeaderPersonId is { } leaderId)
        {
            query = query.Where(g => g.LeaderPersonId == leaderId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = SearchPatterns.Contains(filter.Search.Trim());
            query = query.Where(g =>
                EF.Functions.Like(EF.Functions.Collate(g.Name, ChrmCollations.Search), pattern, SearchPatterns.Escape)
                || EF.Functions.Like(EF.Functions.Collate(g.Leader.FirstName, ChrmCollations.Search), pattern, SearchPatterns.Escape)
                || EF.Functions.Like(EF.Functions.Collate(g.Leader.LastName, ChrmCollations.Search), pattern, SearchPatterns.Escape));
        }

        return await query
            .OrderBy(g => g.Name)
            .Select(g => new GroupListItemDto(
                g.Id,
                g.Name,
                g.Description,
                g.MeetingDay,
                new PersonRefDto(g.Leader.Id, g.Leader.FirstName, g.Leader.LastName, g.Leader.ShowNickname ? g.Leader.Nickname : null),
                g.Memberships.Count(m => m.LeftOn == null),
                g.ArchivedAt != null))
            .ToListAsync(cancellationToken);
    }

    public Task<GroupDetailDto?> GetDetailAsync(Guid id, CancellationToken cancellationToken) =>
        db.Groups.AsNoTracking()
            .Where(g => g.Id == id)
            .Select(g => new GroupDetailDto(
                g.Id,
                g.Name,
                g.Description,
                g.MeetingDay,
                new PersonRefDto(g.Leader.Id, g.Leader.FirstName, g.Leader.LastName, g.Leader.ShowNickname ? g.Leader.Nickname : null),
                g.ArchivedAt != null,
                g.Memberships
                    .Where(m => m.LeftOn == null)
                    .OrderBy(m => m.Person.FirstName).ThenBy(m => m.Person.LastName)
                    .Select(m => new GroupMemberDto(m.PersonId, m.Person.FirstName, m.Person.LastName, m.Person.MembershipStatus, m.JoinedOn, m.Person.ShowNickname ? m.Person.Nickname : null))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<GroupAccessInfo?> GetAccessInfoAsync(Guid id, CancellationToken cancellationToken) =>
        db.Groups.AsNoTracking()
            .Where(g => g.Id == id)
            .Select(g => new GroupAccessInfo(g.Id, g.LeaderPersonId, g.ArchivedAt != null))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> IsActiveMemberAsync(Guid groupId, Guid personId, CancellationToken cancellationToken) =>
        db.GroupMemberships.AnyAsync(m => m.GroupId == groupId && m.PersonId == personId && m.LeftOn == null, cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetLedGroupIdsAsync(Guid personId, CancellationToken cancellationToken) =>
        await db.Groups.AsNoTracking()
            .Where(g => g.LeaderPersonId == personId && g.ArchivedAt == null)
            .Select(g => g.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetMemberGroupIdsAsync(Guid personId, CancellationToken cancellationToken) =>
        await db.GroupMemberships.AsNoTracking()
            .Where(m => m.PersonId == personId && m.LeftOn == null)
            .Select(m => m.GroupId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PersonRefDto>> GetActiveMembersAsync(Guid groupId, CancellationToken cancellationToken) =>
        await db.GroupMemberships.AsNoTracking()
            .Where(m => m.GroupId == groupId && m.LeftOn == null)
            .OrderBy(m => m.Person.FirstName).ThenBy(m => m.Person.LastName)
            .Select(m => new PersonRefDto(m.PersonId, m.Person.FirstName, m.Person.LastName, m.Person.ShowNickname ? m.Person.Nickname : null))
            .ToListAsync(cancellationToken);
}
