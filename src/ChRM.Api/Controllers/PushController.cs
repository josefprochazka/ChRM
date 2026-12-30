using ChRM.Application.Push;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>Oznámení na telefon – každý si je zapíná sám na svém zařízení.</summary>
[ApiController]
[Route("api/push")]
[Produces("application/json")]
[Authorize(Policy = DependencyInjection.SignedInPolicy)]
public sealed class PushController(IPushSubscriptions push) : ControllerBase
{
    /// <summary>Veřejný klíč serveru, bez něj prohlížeč odběr nezaloží.</summary>
    [HttpGet("key")]
    public Task<PushKeyDto> Key(CancellationToken cancellationToken) => push.GetKeyAsync(cancellationToken);

    [HttpPost("subscribe")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Subscribe(PushSubscriptionRequest request, CancellationToken cancellationToken)
    {
        await push.SubscribeAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPost("unsubscribe")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Unsubscribe(PushUnsubscribeRequest request, CancellationToken cancellationToken)
    {
        await push.UnsubscribeAsync(request, cancellationToken);
        return NoContent();
    }
}
