using ChRM.Api.Authorization;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.Notes;
using ChRM.Application.People;
using ChRM.Application.Profile;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>Já v aktuálním kostele.</summary>
[ApiController]
[Route("api/me")]
[Produces("application/json")]
public sealed class MeController(IMeService me, INoteService notes) : ControllerBase
{
    /// <summary>Odklikl jsem informaci o tom, jaké údaje o mně kostel vede.</summary>
    [HttpPost("privacy-notice")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AcknowledgePrivacyNotice(CancellationToken cancellationToken)
    {
        await me.AcknowledgePrivacyNoticeAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>Potvrdil jsem, že mám všechny role a služby.</summary>
    [HttpPost("roles-checked")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ConfirmRoles(CancellationToken cancellationToken)
    {
        await me.ConfirmRolesAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>Moje přezdívka v tomto kostele a jestli ji ukazovat ostatním.</summary>
    [HttpPut("nickname")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetNickname(SetMyNicknameRequest request, CancellationToken cancellationToken)
    {
        await me.SetNicknameAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Lidé, kterým se věnuji.</summary>
    [HttpGet("people")]
    public Task<IReadOnlyList<PersonRefDto>> MyPeople(CancellationToken cancellationToken) => notes.ListMyPeopleAsync(cancellationToken);
}

// Ukázka: tenký controller – jen HTTP a deklarace oprávnění; pravidla a filtrování dat jsou ve službě.
[ApiController]
[Route("api/people")]
[Produces("application/json")]
public sealed class PeopleController(IPeopleService people) : ControllerBase
{
    /// <summary>Seznam lidí s filtry. Bez práva na detail se nevrací e-mail a pokročilé filtry jsou zakázané.</summary>
    [HttpGet]
    [HasPermission(Permissions.PeopleDirectory)]
    public Task<PagedResult<PersonListItemDto>> Search([FromQuery] PersonFilter filter, CancellationToken cancellationToken) =>
        people.SearchAsync(filter, cancellationToken);

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.PeopleDetails)]
    [ProducesResponseType<PersonDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PersonDetailDto> Get(Guid id, CancellationToken cancellationToken) => people.GetAsync(id, cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.PeopleManage)]
    [ProducesResponseType<PersonDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PersonDetailDto>> Create(CreatePersonRequest request, CancellationToken cancellationToken)
    {
        var created = await people.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.PeopleManage)]
    [ProducesResponseType<PersonDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PersonDetailDto> Update(Guid id, UpdatePersonRequest request, CancellationToken cancellationToken) =>
        people.UpdateAsync(id, request, cancellationToken);

    /// <summary>Odebrání člověka (archivace) – okamžitě ztrácí přístup.</summary>
    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.PeopleManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        await people.ArchiveAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/restore")]
    [HasPermission(Permissions.PeopleManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken)
    {
        await people.RestoreAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/services")]
    [HasPermission(Permissions.PeopleManage)]
    public Task<PersonDetailDto> AssignService(Guid id, AssignServiceRequest request, CancellationToken cancellationToken) =>
        people.AssignServiceAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}/services/{serviceTypeId:guid}")]
    [HasPermission(Permissions.PeopleManage)]
    public Task<PersonDetailDto> RemoveService(Guid id, Guid serviceTypeId, CancellationToken cancellationToken) =>
        people.RemoveServiceAsync(id, serviceTypeId, cancellationToken);
}

/// <summary>
/// Poznámky a „kdo se mu věnuje“. Bez atributu oprávnění záměrně: člen bez role Vedouci
/// smí k lidem, kterým se věnuje – rozhoduje vztah, který ověřuje služba.
/// </summary>
[ApiController]
[Route("api/people/{personId:guid}")]
[Produces("application/json")]
public sealed class PersonNotesController(INoteService notes) : ControllerBase
{
    [HttpGet("notes")]
    public Task<IReadOnlyList<NoteDto>> List(Guid personId, CancellationToken cancellationToken) =>
        notes.ListAsync(personId, cancellationToken);

    [HttpPost("notes")]
    [ProducesResponseType<NoteDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<NoteDto>> Create(Guid personId, NoteTextRequest request, CancellationToken cancellationToken)
    {
        var note = await notes.CreateAsync(personId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, note);
    }

    [HttpPut("notes/{noteId:guid}")]
    public Task<NoteDto> Update(Guid personId, Guid noteId, NoteTextRequest request, CancellationToken cancellationToken) =>
        notes.UpdateAsync(personId, noteId, request, cancellationToken);

    [HttpDelete("notes/{noteId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid personId, Guid noteId, CancellationToken cancellationToken)
    {
        await notes.DeleteAsync(personId, noteId, cancellationToken);
        return NoContent();
    }

    [HttpGet("caregivers")]
    public Task<IReadOnlyList<CareAssignmentDto>> Caregivers(Guid personId, CancellationToken cancellationToken) =>
        notes.ListCaregiversAsync(personId, cancellationToken);

    [HttpPost("caregivers")]
    [HasPermission(Permissions.CareManage)]
    public Task<CareAssignmentDto> AssignCaregiver(Guid personId, AssignCaregiverRequest request, CancellationToken cancellationToken) =>
        notes.AssignCaregiverAsync(personId, request, cancellationToken);

    [HttpDelete("caregivers/{assignmentId:guid}")]
    [HasPermission(Permissions.CareManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> EndCare(Guid personId, Guid assignmentId, CancellationToken cancellationToken)
    {
        await notes.EndCareAsync(personId, assignmentId, cancellationToken);
        return NoContent();
    }
}
