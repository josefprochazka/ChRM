using ChRM.Application.Chat;
using ChRM.Application.People;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>Společný chat „Šalomounovo sloupoví“. Číst a psát smí každý v kostele (i nečlen), mazat autor a správce.</summary>
[ApiController]
[Route("api/chat")]
[Produces("application/json")]
public sealed class ChatController(IChatService chat) : ControllerBase
{
    /// <summary>Posledních 100 zpráv, s <paramref name="before"/> stovka před daným časem.</summary>
    [HttpGet]
    public Task<ChatPageDto> List([FromQuery] DateTimeOffset? before, CancellationToken cancellationToken) => chat.ListAsync(before, cancellationToken);

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> Send(SendChatMessageRequest request, CancellationToken cancellationToken)
    {
        var id = await chat.SendAsync(request, cancellationToken);
        return Created("/api/chat", new { id });
    }

    /// <summary>Chat u čtení Bible; s <paramref name="chapter"/> jen to, co se týká jedné kapitoly.</summary>
    [HttpGet("bible")]
    public Task<ChatPageDto> ListBible([FromQuery] string? chapter, [FromQuery] DateTimeOffset? before, CancellationToken cancellationToken) =>
        chat.ListBibleAsync(chapter, before, cancellationToken);

    [HttpPost("bible")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> SendBible(SendBibleMessageRequest request, CancellationToken cancellationToken)
    {
        var id = await chat.SendBibleAsync(request, cancellationToken);
        return Created("/api/chat/bible", new { id });
    }

    /// <summary>Koho jde v chatu označit zavináčem.</summary>
    [HttpGet("people")]
    public Task<IReadOnlyList<PersonRefDto>> People(CancellationToken cancellationToken) => chat.ListPeopleAsync(cancellationToken);

    /// <summary>Kolik mám v obou chatech nepřečtených zpráv.</summary>
    [HttpGet("unread")]
    public Task<ChatUnreadDto> Unread(CancellationToken cancellationToken) => chat.GetUnreadAsync(cancellationToken);

    [HttpPost("seen")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Seen(ChatSeenRequest request, CancellationToken cancellationToken)
    {
        await chat.MarkSeenAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await chat.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
