using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.ServiceTypes;
using ChRM.Domain.Common;
using ChRM.Domain.Groups;
using ChRM.Domain.Services;
using FluentValidation;

namespace ChRM.Application.Groups;

public interface IGroupService
{
    Task<IReadOnlyList<GroupListItemDto>> ListAsync(GroupFilter filter, CancellationToken cancellationToken);

    Task<GroupDetailDto> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<GroupDetailDto> CreateAsync(UpsertGroupRequest request, CancellationToken cancellationToken);

    Task<GroupDetailDto> UpdateAsync(Guid id, UpsertGroupRequest request, CancellationToken cancellationToken);

    Task ArchiveAsync(Guid id, CancellationToken cancellationToken);

    Task<GroupDetailDto> AddMemberAsync(Guid groupId, AddGroupMemberRequest request, CancellationToken cancellationToken);

    Task<GroupDetailDto> RemoveMemberAsync(Guid groupId, Guid personId, CancellationToken cancellationToken);
}

internal sealed class GroupService(
    IGroupRepository groups,
    IPersonRepository people,
    LeaderLabels leaderLabels,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<UpsertGroupRequest> upsertValidator,
    IValidator<AddGroupMemberRequest> addMemberValidator) : IGroupService
{
    /// <summary>Přehled skupinek a jejich vedoucích.</summary>
    public Task<IReadOnlyList<GroupListItemDto>> ListAsync(GroupFilter filter, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.GroupsRead);
        if (filter.IncludeArchived && !currentUser.HasPermission(Permissions.GroupsManage))
        {
            filter = filter with { IncludeArchived = false };
        }

        return groups.ListAsync(filter, cancellationToken);
    }

    /// <summary>Celý detail vidí vedoucí skupinek, admin a členové této skupinky. Kdo smí skupinky jen vidět, dostane jména bez dalších údajů.</summary>
    public async Task<GroupDetailDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var access = await GetAccessInfoAsync(id, cancellationToken);
        var full = await CanEditMembersAsync(cancellationToken)
            || await groups.IsActiveMemberAsync(id, currentUser.PersonId, cancellationToken);
        if (!full && (access.IsArchived || !currentUser.HasPermission(Permissions.GroupsRead)))
        {
            throw new ForbiddenAccessException(L.T("Tuto skupinku vidí jen její vedoucí a členové.", "Only the leader and members can see this group."));
        }

        var detail = await groups.GetDetailAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Skupinka", "Group"), id);
        return full
            ? detail
            : detail with { Members = [.. detail.Members.Select(m => m with { MembershipStatus = null, JoinedOn = null })] };
    }

    public async Task<GroupDetailDto> CreateAsync(UpsertGroupRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.GroupsManage);
        await upsertValidator.ValidateAndThrowAsync(request, cancellationToken);
        await EnsureValidLeaderAsync(request.LeaderPersonId, cancellationToken);

        var group = SmallGroup.Create(request.Name, request.Description, request.MeetingDay, request.LeaderPersonId, clock.Now);
        groups.Add(group);
        await leaderLabels.AddAsync(request.LeaderPersonId, WellKnownServices.GroupLeader, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await groups.GetDetailAsync(group.Id, cancellationToken) ?? throw new NotFoundException(L.T("Skupinka", "Group"), group.Id);
    }

    public async Task<GroupDetailDto> UpdateAsync(Guid id, UpsertGroupRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.GroupsManage);
        await upsertValidator.ValidateAndThrowAsync(request, cancellationToken);

        var group = await LoadAsync(id, cancellationToken);
        if (group.LeaderPersonId != request.LeaderPersonId)
        {
            await EnsureValidLeaderAsync(request.LeaderPersonId, cancellationToken);
            await leaderLabels.AddAsync(request.LeaderPersonId, WellKnownServices.GroupLeader, cancellationToken);
        }

        group.Update(request.Name, request.Description, request.MeetingDay, request.LeaderPersonId);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await groups.GetDetailAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Skupinka", "Group"), id);
    }

    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.GroupsManage);
        var group = await LoadAsync(id, cancellationToken);
        group.Archive(clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<GroupDetailDto> AddMemberAsync(Guid groupId, AddGroupMemberRequest request, CancellationToken cancellationToken)
    {
        await addMemberValidator.ValidateAndThrowAsync(request, cancellationToken);
        await EnsureCanEditMembersAsync(groupId, cancellationToken);

        if (!await people.ExistsAsync(request.PersonId, cancellationToken))
        {
            throw new NotFoundException(L.T("Člověk", "Person"), request.PersonId);
        }

        var group = await LoadAsync(groupId, cancellationToken);
        group.AddMember(request.PersonId, request.JoinedOn ?? clock.Today);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await groups.GetDetailAsync(groupId, cancellationToken) ?? throw new NotFoundException(L.T("Skupinka", "Group"), groupId);
    }

    public async Task<GroupDetailDto> RemoveMemberAsync(Guid groupId, Guid personId, CancellationToken cancellationToken)
    {
        await EnsureCanEditMembersAsync(groupId, cancellationToken);

        var group = await LoadAsync(groupId, cancellationToken);
        group.RemoveMember(personId, clock.Today);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await groups.GetDetailAsync(groupId, cancellationToken) ?? throw new NotFoundException(L.T("Skupinka", "Group"), groupId);
    }

    private async Task<bool> CanEditMembersAsync(CancellationToken cancellationToken) =>
        GroupAccess.CanEditMembers(currentUser, await groups.GetLedGroupIdsAsync(currentUser.PersonId, cancellationToken));

    private async Task EnsureCanEditMembersAsync(Guid groupId, CancellationToken cancellationToken)
    {
        await GetAccessInfoAsync(groupId, cancellationToken); // neexistující skupinka = 404
        if (!await CanEditMembersAsync(cancellationToken))
        {
            throw new ForbiddenAccessException(L.T("Členy může měnit jen vedoucí skupinky nebo správce.", "Only a group leader or an admin can change members."));
        }
    }

    private async Task<GroupAccessInfo> GetAccessInfoAsync(Guid groupId, CancellationToken cancellationToken) =>
        await groups.GetAccessInfoAsync(groupId, cancellationToken) ?? throw new NotFoundException(L.T("Skupinka", "Group"), groupId);

    private async Task<SmallGroup> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await groups.GetAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Skupinka", "Group"), id);

    /// <summary>Vedoucí musí mít přístup do aplikace. Není to role – co smí, určují jeho role.</summary>
    private async Task EnsureValidLeaderAsync(Guid leaderPersonId, CancellationToken cancellationToken)
    {
        var leader = await people.GetAsync(leaderPersonId, cancellationToken)
            ?? throw new NotFoundException(L.T("Člověk", "Person"), leaderPersonId);
        if (!leader.HasAccess || leader.IsArchived)
        {
            throw new DomainException(L.T("Vedoucí skupinky musí mít přístup do aplikace.", "The group leader must have access to the app."));
        }
    }
}
