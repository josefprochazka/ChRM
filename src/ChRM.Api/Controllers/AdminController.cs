using ChRM.Api.Authorization;
using ChRM.Application.Admin;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.Import;
using ChRM.Application.People;
using ChRM.Application.ServiceTypes;
using ChRM.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

public sealed record ViewAsTicketResponse(string Ticket);

/// <summary>Admin obrazovka – přístupy, role a přehled oprávnění.</summary>
[ApiController]
[Route("api/admin")]
[Produces("application/json")]
[HasPermission(Permissions.AccessManage)]
public sealed class AdminController(IAccessService access, IViewAsService viewAs) : ControllerBase
{
    /// <summary>Lístek na pohled očima jiného člověka (jen čtení, dvě hodiny). Zapíše se do auditu.</summary>
    [HttpPost("users/{personId:guid}/view-as")]
    public async Task<ViewAsTicketResponse> ViewAs(Guid personId, CancellationToken cancellationToken) =>
        new(await viewAs.StartAsync(personId, cancellationToken));

    [HttpGet("users")]
    public Task<IReadOnlyList<AdminUserDto>> Users(CancellationToken cancellationToken) => access.ListUsersAsync(cancellationToken);

    /// <summary>Které role a služby zpřístupňují co.</summary>
    [HttpGet("permissions")]
    public Task<PermissionOverviewDto> PermissionOverview(CancellationToken cancellationToken) => access.GetOverviewAsync(cancellationToken);

    /// <summary>Nastaví, co role v kostele smí (null = vrátit výchozí).</summary>
    [HttpPut("roles/{role}/permissions")]
    public Task<PermissionOverviewDto> SetRolePermissions(string role, SetRolePermissionsRequest request, CancellationToken cancellationToken) =>
        access.SetRolePermissionsAsync(role, request, cancellationToken);

    [HttpPost("users/{personId:guid}/access")]
    public Task<GrantAccessResultDto> GrantAccess(Guid personId, GrantAccessRequest request, CancellationToken cancellationToken) =>
        access.GrantAccessAsync(personId, request, cancellationToken);

    /// <summary>Odebrání přístupu – další požadavek člověka už neprojde.</summary>
    [HttpDelete("users/{personId:guid}/access")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeAccess(Guid personId, CancellationToken cancellationToken)
    {
        await access.RevokeAccessAsync(personId, cancellationToken);
        return NoContent();
    }

    [HttpPost("users/{personId:guid}/invitation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResendInvitation(Guid personId, CancellationToken cancellationToken)
    {
        await access.ResendInvitationAsync(personId, cancellationToken);
        return NoContent();
    }

    [HttpPut("users/{personId:guid}/roles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetRoles(Guid personId, SetRolesRequest request, CancellationToken cancellationToken)
    {
        await access.SetRolesAsync(personId, request, cancellationToken);
        return NoContent();
    }
}

/// <summary>Auditní záznam má vlastní právo – správce ho může povolit i roli, která přístupy nespravuje.</summary>
[ApiController]
[Route("api/admin/audit")]
[Produces("application/json")]
[HasPermission(Permissions.AuditRead)]
public sealed class AuditController(IAccessService access) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AuditEntryDto>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        access.ListAuditAsync(page, pageSize, cancellationToken);
}

[ApiController]
[Route("api/service-types")]
[Produces("application/json")]
public sealed class ServiceTypesController(IServiceTypeService serviceTypes) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.PeopleDirectory)]
    public Task<IReadOnlyList<ServiceTypeDto>> List([FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
        serviceTypes.ListAsync(includeInactive, cancellationToken);

    /// <summary>„Role a štítky“ – starší, vedoucí a služby i s lidmi.</summary>
    [HttpGet("teams")]
    [HasPermission(Permissions.TeamsRead)]
    public Task<IReadOnlyList<TeamDto>> Teams(CancellationToken cancellationToken) => serviceTypes.ListTeamsAsync(cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.ServiceTypesManage)]
    [ProducesResponseType<ServiceTypeDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ServiceTypeDto>> Create(CreateServiceTypeRequest request, CancellationToken cancellationToken)
    {
        var created = await serviceTypes.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.ServiceTypesManage)]
    public Task<ServiceTypeDto> Update(Guid id, UpdateServiceTypeRequest request, CancellationToken cancellationToken) =>
        serviceTypes.UpdateAsync(id, request, cancellationToken);
}

/// <summary>Import lidí z CSV (export z Google Sheets). Nejdřív náhled, pak import.</summary>
[ApiController]
[Route("api/import/people")]
[Produces("application/json")]
[HasPermission(Permissions.PeopleImport)]
[RequestSizeLimit(MaxFileSize)]
public sealed class ImportController(IImportService import) : ControllerBase
{
    private const int MaxFileSize = 1024 * 1024;

    [HttpPost("preview")]
    [Consumes("multipart/form-data")]
    public async Task<ImportResultDto> Preview(IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return await import.PreviewAsync(stream, cancellationToken);
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<ImportResultDto> Import(IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return await import.ImportAsync(stream, cancellationToken);
    }
}

/// <summary>
/// Sekce omezené na službu, ne na roli. Hudební sekci vidí jen lidé se službou „hudebnik“ (a admin).
/// </summary>
[ApiController]
[Route("api/sections")]
[Produces("application/json")]
public sealed class SectionsController(IPeopleService people) : ControllerBase
{
    // Ukázka: policy podle služby (štítku) – [RequireService] místo [Authorize(Roles = ...)].
    [HttpGet("music/musicians")]
    [RequireService(ServiceSections.MusicianServiceCode)]
    public Task<IReadOnlyList<PersonRefDto>> Musicians(CancellationToken cancellationToken) =>
        people.ListByServiceAsync(ServiceSections.MusicianServiceCode, cancellationToken);
}
