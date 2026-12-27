using System.Text;
using ChRM.Api.Authorization;
using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Churches;
using ChRM.Application.Schedule;
using ChRM.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ChRM.Api.Controllers;

/// <summary>Rozpis služeb – tabulka jako v sheetu, moje služby, nepřítomnost.</summary>
[ApiController]
[Route("api/schedule")]
[Produces("application/json")]
[HasPermission(Permissions.ScheduleRead)]
public sealed class ScheduleController(IScheduleService schedule) : ControllerBase
{
    [HttpGet]
    public Task<ScheduleDto> Get([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        schedule.GetAsync(from, to, cancellationToken);

    /// <summary>Lidé k výběru do buňky (se službami, aby šlo nabídnout nejdřív ty správné).</summary>
    [HttpGet("candidates")]
    [HasPermission(Permissions.ScheduleEdit)]
    public Task<IReadOnlyList<ScheduleCandidateDto>> Candidates(CancellationToken cancellationToken) =>
        schedule.ListCandidatesAsync(cancellationToken);

    /// <summary>Písně k výběru do písňových sloupců.</summary>
    [HttpGet("songs")]
    [HasPermission(Permissions.ScheduleEdit)]
    public Task<IReadOnlyList<ScheduleSongDto>> Songs(CancellationToken cancellationToken) => schedule.ListSongsAsync(cancellationToken);

    /// <summary>Zapíše písně jedné buňky (první, druhá, písně po kázání).</summary>
    [HttpPut("songs")]
    [HasPermission(Permissions.ScheduleEdit)]
    public Task<ScheduleDayDto> UpdateSongs(UpdateSongCellRequest request, CancellationToken cancellationToken) =>
        schedule.UpdateSongsAsync(request, cancellationToken);

    [HttpPut("cells")]
    [HasPermission(Permissions.ScheduleEdit)]
    public Task<ScheduleDayDto> UpdateCell(UpdateCellRequest request, CancellationToken cancellationToken) =>
        schedule.UpdateCellAsync(request, cancellationToken);

    [HttpPut("days")]
    [HasPermission(Permissions.ScheduleEdit)]
    public Task<ScheduleDayDto> UpdateDay(UpdateDayRequest request, CancellationToken cancellationToken) =>
        schedule.UpdateDayAsync(request, cancellationToken);

    /// <summary>Mimořádný den (Velký pátek, Štědrý den…).</summary>
    [HttpPost("days")]
    [HasPermission(Permissions.ScheduleEdit)]
    public Task<ScheduleDayDto> AddDay(AddDayRequest request, CancellationToken cancellationToken) =>
        schedule.AddDayAsync(request, cancellationToken);

    [HttpDelete("days/{date}")]
    [HasPermission(Permissions.ScheduleEdit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveDay(DateOnly date, CancellationToken cancellationToken)
    {
        await schedule.RemoveDayAsync(date, cancellationToken);
        return NoContent();
    }

    [HttpGet("my")]
    public Task<MyScheduleDto> Mine(CancellationToken cancellationToken) => schedule.GetMineAsync(cancellationToken);

    [HttpPost("my/signup")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SignUp(SelfCellRequest request, CancellationToken cancellationToken)
    {
        await schedule.SignUpAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPost("my/withdraw")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Withdraw(SelfCellRequest request, CancellationToken cancellationToken)
    {
        await schedule.WithdrawAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPost("my/decline")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Decline(DeclineRequest request, CancellationToken cancellationToken)
    {
        await schedule.DeclineAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPut("my/unavailable")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetUnavailable(SetUnavailableRequest request, CancellationToken cancellationToken)
    {
        await schedule.SetUnavailableAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Odkaz na kalendář služeb pro telefon. reset=true vytvoří nový (starý přestane fungovat).</summary>
    [HttpPost("my/calendar")]
    public Task<CalendarTokenDto> CalendarToken([FromQuery] bool reset, CancellationToken cancellationToken) =>
        schedule.GetCalendarTokenAsync(reset, cancellationToken);
}

/// <summary>Nastavení sloupců rozpisu (admin).</summary>
[ApiController]
[Route("api/schedule/columns")]
[Produces("application/json")]
[HasPermission(Permissions.ScheduleSetup)]
public sealed class ScheduleColumnsController(IScheduleColumnService columns) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ScheduleColumnDto>> List(CancellationToken cancellationToken) => columns.ListAsync(true, cancellationToken);

    [HttpPost]
    public Task<ScheduleColumnDto> Create(UpsertColumnRequest request, CancellationToken cancellationToken) =>
        columns.CreateAsync(request, cancellationToken);

    [HttpPut("{id:guid}")]
    public Task<ScheduleColumnDto> Update(Guid id, UpsertColumnRequest request, CancellationToken cancellationToken) =>
        columns.UpdateAsync(id, request, cancellationToken);

    [HttpPut("order")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reorder(ReorderColumnsRequest request, CancellationToken cancellationToken)
    {
        await columns.ReorderAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await columns.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

public sealed record SchedulePasteRequest(string Text, bool CreateMissingPeople, bool SkipNewColumns = false);

/// <param name="Header">Řádek s nadpisy sheetu (web si ho pamatuje); netřeba, když je vložený spolu s týdnem.</param>
public sealed record ScheduleWeekRequest(string? Header, string Row, bool Overwrite, bool Commit);

/// <summary>
/// Přenos rozpisu ze sheetu: buď vložené buňky (Ctrl+C / Ctrl+V), nebo soubor XLSX/CSV. Nejdřív náhled, pak import.
/// Jde pouštět opakovaně – přenese jen to, co se v sheetu změnilo.
/// </summary>
[ApiController]
[Route("api/schedule/import")]
[Produces("application/json")]
[HasPermission(Permissions.ScheduleSetup)]
[RequestSizeLimit(MaxSize)]
public sealed class ScheduleImportController(IScheduleImportService import, ITableReader reader) : ControllerBase
{
    private const int MaxSize = 15 * 1024 * 1024;

    [HttpPost("paste/preview")]
    public Task<ScheduleImportResultDto> PastePreview(SchedulePasteRequest request, CancellationToken cancellationToken) =>
        import.PreviewAsync(reader.Read(request.Text), new(request.CreateMissingPeople, request.SkipNewColumns), cancellationToken);

    [HttpPost("paste")]
    public Task<ScheduleImportResultDto> Paste(SchedulePasteRequest request, CancellationToken cancellationToken) =>
        import.ImportAsync(reader.Read(request.Text), new(request.CreateMissingPeople, request.SkipNewColumns), cancellationToken);

    /// <summary>Jeden týden ze sheetu – jen správce. Server odmítne víc než jedno datum.</summary>
    [HttpPost("week")]
    [HasPermission(Permissions.AccessManage)]
    public Task<ScheduleImportResultDto> Week(ScheduleWeekRequest request, CancellationToken cancellationToken) =>
        import.ImportWeekAsync(reader.Read(request.Header ?? string.Empty), reader.Read(request.Row), request.Overwrite, request.Commit, cancellationToken);

    [HttpPost("file/preview")]
    [Consumes("multipart/form-data")]
    public async Task<ScheduleImportResultDto> FilePreview(
        IFormFile file, [FromForm] bool createMissingPeople, [FromForm] bool skipNewColumns, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return await import.PreviewAsync(await reader.ReadAsync(stream, cancellationToken), new(createMissingPeople, skipNewColumns), cancellationToken);
    }

    [HttpPost("file")]
    [Consumes("multipart/form-data")]
    public async Task<ScheduleImportResultDto> File(
        IFormFile file, [FromForm] bool createMissingPeople, [FromForm] bool skipNewColumns, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return await import.ImportAsync(await reader.ReadAsync(stream, cancellationToken), new(createMissingPeople, skipNewColumns), cancellationToken);
    }

    /// <summary>Přiřadí jméno ze sheetu člověku (uloží ho jako přezdívku).</summary>
    [HttpPost("alias")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Alias(AssignAliasRequest request, CancellationToken cancellationToken)
    {
        await import.AssignAliasAsync(request, cancellationToken);
        return NoContent();
    }
}

/// <summary>Kalendář pro odběr (Google Kalendář, iPhone) – bez přihlášení, jen podle tajného odkazu.</summary>
[ApiController]
[Route("cal")]
[AllowAnonymous]
[EnableRateLimiting(DependencyInjection.AuthRateLimitPolicy)]
public sealed class CalendarController(ICalendarFeed feed) : ControllerBase
{
    [HttpGet("{token}.ics")]
    public async Task<IActionResult> Get(string token, CancellationToken cancellationToken)
    {
        var calendar = await feed.GetAsync(token, cancellationToken);
        return calendar is null ? NotFound() : File(Encoding.UTF8.GetBytes(calendar), "text/calendar; charset=utf-8", "sluzby.ics");
    }
}

/// <summary>Nastavení kostela a žádosti o vstup (admin).</summary>
[ApiController]
[Route("api/church")]
[Produces("application/json")]
[HasPermission(Permissions.ChurchManage)]
public sealed class ChurchAdminController(IChurchAdminService church) : ControllerBase
{
    [HttpGet]
    public Task<ChurchSettingsDto> Get(CancellationToken cancellationToken) => church.GetSettingsAsync(cancellationToken);

    [HttpPut]
    public Task<ChurchSettingsDto> Update(UpdateChurchRequest request, CancellationToken cancellationToken) =>
        church.UpdateAsync(request, cancellationToken);

    [HttpPost("invite-code")]
    public Task<ChurchSettingsDto> RegenerateInviteCode(CancellationToken cancellationToken) =>
        church.RegenerateInviteCodeAsync(cancellationToken);

    [HttpGet("join-requests")]
    [HasPermission(Permissions.AccessManage)]
    public Task<IReadOnlyList<JoinRequestDto>> JoinRequests(CancellationToken cancellationToken) =>
        church.ListJoinRequestsAsync(cancellationToken);

    [HttpPost("join-requests/{id:guid}/approve")]
    [HasPermission(Permissions.AccessManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Approve(Guid id, ApproveJoinRequest request, CancellationToken cancellationToken)
    {
        await church.ApproveAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("join-requests/{id:guid}/reject")]
    [HasPermission(Permissions.AccessManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reject(Guid id, CancellationToken cancellationToken)
    {
        await church.RejectAsync(id, cancellationToken);
        return NoContent();
    }
}
