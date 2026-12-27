using ChRM.Api.Authorization;
using ChRM.Application.Authorization;
using ChRM.Application.Elders;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>Zápisky ze staršovstva – jen pro roli Starší a admina.</summary>
[ApiController]
[Route("api/elders/notes")]
[Produces("application/json")]
[HasPermission(Permissions.EldersNotes)]
public sealed class EldersController(IElderNoteService notes) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ElderNoteListItemDto>> List(CancellationToken cancellationToken) => notes.ListAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ElderNoteDto> Get(Guid id, CancellationToken cancellationToken) => notes.GetAsync(id, cancellationToken);

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(UpsertElderNoteRequest request, CancellationToken cancellationToken)
    {
        var id = await notes.CreateAsync(request, cancellationToken);
        return Created($"/api/elders/notes/{id}", new { id });
    }

    /// <summary>Průběžné ukládání z editoru; 409, když zápis mezitím změnil někdo jiný.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ElderNoteSavedDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<ElderNoteSavedDto> Update(Guid id, UpsertElderNoteRequest request, CancellationToken cancellationToken) =>
        notes.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await notes.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
