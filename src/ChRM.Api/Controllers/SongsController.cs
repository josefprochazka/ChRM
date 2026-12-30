using ChRM.Api.Authorization;
using ChRM.Application.Authorization;
using ChRM.Application.Bands;
using ChRM.Application.Songs;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>Modul Písně – číst i upravovat smí hudebníci, vedoucí kapel a admin.</summary>
[ApiController]
[Route("api/songs")]
[Produces("application/json")]
[HasPermission(Permissions.SongsRead)]
public sealed class SongsController(ISongService songs) : ControllerBase
{
    /// <summary>Záloha ze songs-names-analyzer má kolem 70 kB; víc nepustíme.</summary>
    private const long MaxImportBytes = 5 * 1024 * 1024;

    private const int MaxChordProFiles = 500;

    [HttpGet]
    public Task<IReadOnlyList<SongListItemDto>> List(CancellationToken cancellationToken) => songs.ListAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<SongDetailDto> Get(Guid id, CancellationToken cancellationToken) => songs.GetAsync(id, cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.SongsEdit)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(UpsertSongRequest request, CancellationToken cancellationToken)
    {
        var id = await songs.CreateAsync(request, cancellationToken);
        return Created($"/api/songs/{id}", new { id });
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.SongsEdit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, UpsertSongRequest request, CancellationToken cancellationToken)
    {
        await songs.UpdateAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/archive")]
    [HasPermission(Permissions.SongsEdit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        await songs.SetArchivedAsync(id, true, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/restore")]
    [HasPermission(Permissions.SongsEdit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken)
    {
        await songs.SetArchivedAsync(id, false, cancellationToken);
        return NoContent();
    }

    /// <summary>Štítek „Nehrát“ – jen Hudebník, Starší, Vikář a Správce (hlídá služba).</summary>
    [HttpPut("{id:guid}/banned")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetBanned(Guid id, SetSongBannedRequest request, CancellationToken cancellationToken)
    {
        await songs.SetBannedAsync(id, request.Banned, cancellationToken);
        return NoContent();
    }

    /// <summary>Co se v daný den zpívalo (nahradí seznam pro ten den).</summary>
    [HttpPut("plays")]
    [HasPermission(Permissions.SongsEdit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetPlays(SetPlaysRequest request, CancellationToken cancellationToken)
    {
        await songs.SetPlaysAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Import JSON zálohy ze songs-names-analyzer (songs + history). Opakovaný import nic nezdvojí.</summary>
    [HttpPost("import/songs-analyzer")]
    [HasPermission(Permissions.SongsEdit)]
    [RequestSizeLimit(MaxImportBytes)]
    public async Task<ActionResult<SongImportResultDto>> Import(IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return await songs.ImportSongsAnalyzerAsync(stream, cancellationToken);
    }

    /// <summary>Import textů s akordy – víc souborů ChordPro najednou. Existující texty nepřepisuje.</summary>
    [HttpPost("import/chordpro")]
    [HasPermission(Permissions.SongsEdit)]
    [RequestSizeLimit(MaxImportBytes)]
    public async Task<ActionResult<ChordProImportResultDto>> ImportChordPro(IFormFileCollection files, CancellationToken cancellationToken)
    {
        if (files.Count is 0 or > MaxChordProFiles)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: L.T($"Vyber 1 až {MaxChordProFiles} souborů.", $"Choose 1 to {MaxChordProFiles} files."));
        }

        var uploads = new List<ChordProUpload>(files.Count);
        foreach (var file in files)
        {
            using var reader = new StreamReader(file.OpenReadStream());
            uploads.Add(new ChordProUpload(file.FileName, await reader.ReadToEndAsync(cancellationToken)));
        }

        return await songs.ImportChordProAsync(uploads, cancellationToken);
    }
}

/// <summary>Modul Kapely – číst smí hudebníci, spravovat admin.</summary>
[ApiController]
[Route("api/bands")]
[Produces("application/json")]
[HasPermission(Permissions.BandsRead)]
public sealed class BandsController(IBandService bands, IBandRotationService rotation) : ControllerBase
{
    /// <summary>Střídání kapel a nejbližší neděle podle něj.</summary>
    [HttpGet("rotation")]
    public Task<BandRotationDto> GetRotation(CancellationToken cancellationToken) => rotation.GetAsync(cancellationToken);

    /// <summary>Nové střídání od dané neděle; dřívější neděle se nemění.</summary>
    [HttpPut("rotation")]
    [HasPermission(Permissions.ScheduleEdit)]
    public Task<BandRotationDto> SetRotation(SetBandRotationRequest request, CancellationToken cancellationToken) =>
        rotation.SetAsync(request, cancellationToken);

    /// <summary>Prohodí kapely dvou nedělí, zbytek pořadí běží dál.</summary>
    [HttpPost("rotation/swap")]
    [HasPermission(Permissions.ScheduleEdit)]
    public Task<BandRotationDto> Swap(SwapBandsRequest request, CancellationToken cancellationToken) =>
        rotation.SwapAsync(request, cancellationToken);

    [HttpGet]
    public Task<IReadOnlyList<BandDto>> List(CancellationToken cancellationToken) => bands.ListAsync(cancellationToken);

    [HttpPost]
    [HasPermission(Permissions.BandsManage)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(UpsertBandRequest request, CancellationToken cancellationToken)
    {
        var id = await bands.CreateAsync(request, cancellationToken);
        return Created($"/api/bands/{id}", new { id });
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.BandsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, UpsertBandRequest request, CancellationToken cancellationToken)
    {
        await bands.UpdateAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.BandsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await bands.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:guid}/members/{personId:guid}")]
    [HasPermission(Permissions.BandsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetMember(Guid id, Guid personId, SetBandMemberRequest request, CancellationToken cancellationToken)
    {
        await bands.SetMemberAsync(id, personId, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/members/{personId:guid}")]
    [HasPermission(Permissions.BandsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveMember(Guid id, Guid personId, CancellationToken cancellationToken)
    {
        await bands.RemoveMemberAsync(id, personId, cancellationToken);
        return NoContent();
    }
}
