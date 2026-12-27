using ChRM.Application.Bible;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>Čtecí plán a komentáře k Bibli – osobní, patří k účtu a fungují i bez kostela.</summary>
[ApiController]
[Route("api/bible")]
[Produces("application/json")]
[Authorize(Policy = DependencyInjection.SignedInPolicy)]
public sealed class BibleController(IBibleService bible) : ControllerBase
{
    [HttpGet("books")]
    public IReadOnlyList<BibleBookDto> Books() => bible.ListBooks();

    /// <summary>Plán na rok (výchozí je letošní) a co už mám přečtené.</summary>
    [HttpGet("plan")]
    public Task<ReadingPlanDto> Plan([FromQuery] int? year, CancellationToken cancellationToken) => bible.GetPlanAsync(year, cancellationToken);

    [HttpPut("read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Mark(MarkReadRequest request, CancellationToken cancellationToken)
    {
        await bible.MarkAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpGet("text/{translation}/{chapter}")]
    public Task<BibleChapterDto> Chapter(string translation, string chapter, CancellationToken cancellationToken) =>
        bible.GetChapterAsync(translation, chapter, cancellationToken);

    /// <summary>Čím se komentáře píšou (vlastní klíč, společný, žádný). Klíč samotný se nikdy nevrací.</summary>
    [HttpGet("key")]
    public Task<CommentKeyDto> Key(CancellationToken cancellationToken) => bible.GetKeyAsync(cancellationToken);

    [HttpGet("comments")]
    public Task<IReadOnlyList<BibleCommentDto>> Comments(CancellationToken cancellationToken) => bible.ListCommentsAsync(cancellationToken);

    /// <summary>Napíše komentář. Když stejný už mám, vrátí uložený a AI se neptá.</summary>
    [HttpPost("comments")]
    public Task<BibleCommentDto> Write(WriteCommentRequest request, CancellationToken cancellationToken) => bible.WriteCommentAsync(request, cancellationToken);

    [HttpDelete("comments/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await bible.DeleteCommentAsync(id, cancellationToken);
        return NoContent();
    }
}
