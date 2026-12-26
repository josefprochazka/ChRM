using ChRM.Api.Authorization;
using ChRM.Application.Authorization;
using ChRM.Application.RoleRequests;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>Žádosti o role a štítky. Požádat smí každý v kostele (i nečlen), rozhoduje správce.</summary>
[ApiController]
[Route("api/role-requests")]
[Produces("application/json")]
public sealed class RoleRequestsController(IRoleRequestService roleRequests) : ControllerBase
{
    [HttpGet("my")]
    public Task<IReadOnlyList<RoleOptionDto>> My(CancellationToken cancellationToken) => roleRequests.ListMyOptionsAsync(cancellationToken);

    [HttpPost("my")]
    [ProducesResponseType<IReadOnlyList<RoleOptionDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<RoleOptionDto>> Send(CreateRoleRequests request, CancellationToken cancellationToken) =>
        roleRequests.RequestAsync(request, cancellationToken);

    /// <summary>Vzít žádost zpět.</summary>
    [HttpDelete("my/{code}")]
    public Task<IReadOnlyList<RoleOptionDto>> Cancel(string code, CancellationToken cancellationToken) => roleRequests.CancelAsync(code, cancellationToken);

    [HttpGet]
    [HasPermission(Permissions.AccessManage)]
    public Task<IReadOnlyList<RoleRequestDto>> Pending(CancellationToken cancellationToken) => roleRequests.ListPendingAsync(cancellationToken);

    [HttpPost("decide")]
    [HasPermission(Permissions.AccessManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Decide(DecideRoleRequests request, CancellationToken cancellationToken)
    {
        await roleRequests.DecideAsync(request, cancellationToken);
        return NoContent();
    }
}
