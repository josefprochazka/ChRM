using ChRM.Api.Authorization;
using ChRM.Application.Authorization;
using ChRM.Application.Groups;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>
/// Skupinky. Seznam a jména členů vidí, kdo má právo vidět skupinky; docházku jen vedoucí dané skupinky a admin –
/// to nejde vyjádřit rolí, proto vztah „je vedoucí této skupinky“ ověřuje služba.
/// </summary>
[ApiController]
[Route("api/groups")]
[Produces("application/json")]
public sealed class GroupsController(IGroupService groups, IAttendanceService attendance) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.GroupsRead)]
    public Task<IReadOnlyList<GroupListItemDto>> List([FromQuery] GroupFilter filter, CancellationToken cancellationToken) =>
        groups.ListAsync(filter, cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<GroupDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<GroupDetailDto> Get(Guid id, CancellationToken cancellationToken) => groups.GetAsync(id, cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.GroupsManage)]
    [ProducesResponseType<GroupDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<GroupDetailDto>> Create(UpsertGroupRequest request, CancellationToken cancellationToken)
    {
        var created = await groups.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.GroupsManage)]
    public Task<GroupDetailDto> Update(Guid id, UpsertGroupRequest request, CancellationToken cancellationToken) =>
        groups.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.GroupsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        await groups.ArchiveAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/members")]
    public Task<GroupDetailDto> AddMember(Guid id, AddGroupMemberRequest request, CancellationToken cancellationToken) =>
        groups.AddMemberAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}/members/{personId:guid}")]
    public Task<GroupDetailDto> RemoveMember(Guid id, Guid personId, CancellationToken cancellationToken) =>
        groups.RemoveMemberAsync(id, personId, cancellationToken);

    /// <summary>Docházka jednoho týdne (libovolný den týdne → pondělí).</summary>
    [HttpGet("{id:guid}/attendance/week")]
    public Task<WeekAttendanceDto> GetWeek(Guid id, [FromQuery] DateOnly week, CancellationToken cancellationToken) =>
        attendance.GetWeekAsync(id, week, cancellationToken);

    [HttpPut("{id:guid}/attendance/week")]
    public Task<WeekAttendanceDto> SaveWeek(Guid id, SaveAttendanceRequest request, CancellationToken cancellationToken) =>
        attendance.SaveWeekAsync(id, request, cancellationToken);

    /// <summary>Přehled, kdo chodí a kdy (výchozí posledních 12 týdnů).</summary>
    [HttpGet("{id:guid}/attendance")]
    public Task<AttendanceOverviewDto> Overview(Guid id, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        attendance.GetOverviewAsync(id, from, to, cancellationToken);
}
