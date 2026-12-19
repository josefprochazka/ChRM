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
    public Task<IReadOnlyList<ElderNoteDto>> List(CancellationToken cancellationToken) => notes.ListAsync(cancellationToken);

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(UpsertElderNoteRequest request, CancellationToken cancellationToken)
    {
        var id = await notes.CreateAsync(request, cancellationToken);
        return Created($"/api/elders/notes/{id}", new { id });
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, UpsertElderNoteRequest request, CancellationToken cancellationToken)
    {
        await notes.UpdateAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await notes.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
