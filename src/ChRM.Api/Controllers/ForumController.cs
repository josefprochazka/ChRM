using ChRM.Application.Forum;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>Fórum „Šalomounovo sloupoví“. Číst a psát smí každý v kostele (i nečlen), mazat autor a správce.</summary>
[ApiController]
[Route("api/forum/topics")]
[Produces("application/json")]
public sealed class ForumController(IForumService forum) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ForumTopicListItemDto>> List(CancellationToken cancellationToken) => forum.ListAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ForumTopicDto> Get(Guid id, CancellationToken cancellationToken) => forum.GetAsync(id, cancellationToken);

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateForumTopicRequest request, CancellationToken cancellationToken)
    {
        var id = await forum.CreateTopicAsync(request, cancellationToken);
        return Created($"/api/forum/topics/{id}", new { id });
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await forum.DeleteTopicAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{topicId:guid}/replies")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> Reply(Guid topicId, CreateForumReplyRequest request, CancellationToken cancellationToken)
    {
        var id = await forum.ReplyAsync(topicId, request, cancellationToken);
        return Created($"/api/forum/topics/{topicId}", new { id });
    }

    [HttpDelete("{topicId:guid}/replies/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteReply(Guid topicId, Guid id, CancellationToken cancellationToken)
    {
        await forum.DeleteReplyAsync(topicId, id, cancellationToken);
        return NoContent();
    }
}
