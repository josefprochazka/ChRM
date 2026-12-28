using System.Text.Json;
using ChRM.Api.Authorization;
using ChRM.Application.Authorization;
using ChRM.Application.Elders;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>Agenda, lidé a úkoly staršovstva – jen starší, vikář a správce. PUT mění jen poslaná pole.</summary>
[ApiController]
[Route("api/elders")]
[Produces("application/json")]
[HasPermission(Permissions.EldersNotes)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ElderBoardController(IElderBoardService board, IElderImportService import) : ControllerBase
{
    private const int MaxFileSize = 15 * 1024 * 1024;

    [HttpGet("people")]
    public Task<IReadOnlyList<ElderPersonDto>> People(CancellationToken cancellationToken) => board.ListPeopleAsync(cancellationToken);

    [HttpGet("agenda")]
    public Task<ElderAgendaDto> Agenda(CancellationToken cancellationToken, [FromQuery] int take = 10) =>
        board.GetAgendaAsync(take, cancellationToken);

    [HttpPost("meetings")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateMeeting(CreateElderMeetingRequest request, CancellationToken cancellationToken) =>
        CreatedWithId(await board.CreateMeetingAsync(request, cancellationToken));

    [HttpPut("meetings/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateMeeting(Guid id, UpdateElderMeetingRequest request, CancellationToken cancellationToken)
    {
        await board.UpdateMeetingAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("meetings/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteMeeting(Guid id, CancellationToken cancellationToken)
    {
        await board.DeleteMeetingAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("items")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateItem(CreateElderItemRequest request, CancellationToken cancellationToken) =>
        CreatedWithId(await board.CreateItemAsync(request, cancellationToken));

    [HttpPut("items/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateItem(Guid id, UpdateElderItemRequest request, CancellationToken cancellationToken)
    {
        await board.UpdateItemAsync(id, request, cancellationToken);
        return NoContent();
    }

    /// <summary>Jiné pořadí, jiné setkání, nebo zpátky mezi témata na příště.</summary>
    [HttpPost("items/{id:guid}/move")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MoveItem(Guid id, MoveElderItemRequest request, CancellationToken cancellationToken)
    {
        await board.MoveItemAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("items/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteItem(Guid id, CancellationToken cancellationToken)
    {
        await board.DeleteItemAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("cases")]
    public Task<IReadOnlyList<ElderCaseDto>> Cases(CancellationToken cancellationToken) => board.ListCasesAsync(cancellationToken);

    [HttpPost("cases")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateCase(CreateElderCaseRequest request, CancellationToken cancellationToken) =>
        CreatedWithId(await board.CreateCaseAsync(request, cancellationToken));

    [HttpPut("cases/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateCase(Guid id, UpdateElderCaseRequest request, CancellationToken cancellationToken)
    {
        await board.UpdateCaseAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("cases/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteCase(Guid id, CancellationToken cancellationToken)
    {
        await board.DeleteCaseAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("tasks")]
    public Task<IReadOnlyList<ElderTaskDto>> Tasks(CancellationToken cancellationToken) => board.ListTasksAsync(cancellationToken);

    /// <summary>Moje nevyřešené úkoly – na úvodní stránku.</summary>
    [HttpGet("tasks/mine")]
    public Task<IReadOnlyList<ElderTaskDto>> MyTasks(CancellationToken cancellationToken) => board.ListMyTasksAsync(cancellationToken);

    [HttpPost("tasks")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateTask(CreateElderTaskRequest request, CancellationToken cancellationToken) =>
        CreatedWithId(await board.CreateTaskAsync(request, cancellationToken));

    [HttpPut("tasks/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateTask(Guid id, UpdateElderTaskRequest request, CancellationToken cancellationToken)
    {
        await board.UpdateTaskAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("tasks/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTask(Guid id, CancellationToken cancellationToken)
    {
        await board.DeleteTaskAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Sheet staršovstva (.xlsx).</summary>
    /// <param name="aliases">JSON {"jméno ze sheetu": "id člověka"}.</param>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxFileSize)]
    public async Task<ActionResult<ElderImportResultDto>> Import(
        IFormFile file, [FromForm] string? aliases, [FromForm] bool commit, CancellationToken cancellationToken)
    {
        Dictionary<string, Guid>? names;
        try
        {
            names = string.IsNullOrWhiteSpace(aliases) ? [] : JsonSerializer.Deserialize<Dictionary<string, Guid>>(aliases);
        }
        catch (JsonException)
        {
            return BadRequest();
        }

        await using var stream = file.OpenReadStream();
        return await import.ImportAsync(stream, names ?? [], commit, cancellationToken);
    }

    private CreatedResult CreatedWithId(Guid id) => Created((string?)null, new { id });
}
