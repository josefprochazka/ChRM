using FluentValidation;

namespace ChRM.Application.Push;

/// <summary>Odběr oznámení jednoho zařízení, jak ho dá prohlížeč (PushSubscription).</summary>
public sealed record PushSubscriptionRequest(string Endpoint, string P256dh, string Auth);

public sealed record PushKeyDto(string PublicKey);

public sealed record PushUnsubscribeRequest(string Endpoint);

/// <summary>Oznámení na telefon. Zapíná si je každý sám na svém zařízení.</summary>
public interface IPushSubscriptions
{
    Task<PushKeyDto> GetKeyAsync(CancellationToken cancellationToken);

    Task SubscribeAsync(PushSubscriptionRequest request, CancellationToken cancellationToken);

    Task UnsubscribeAsync(PushUnsubscribeRequest request, CancellationToken cancellationToken);
}

/// <summary>Řekne o nové zprávě v chatu těm, kdo mají zapnutá oznámení. Neblokuje odeslání zprávy.</summary>
public interface IChatNotifier
{
    void MessageSent(Guid organizationId, Guid messageId);
}

internal sealed class PushSubscriptionRequestValidator : AbstractValidator<PushSubscriptionRequest>
{
    /// <summary>Oznamovací služby prohlížečů. Na jinou adresu server nic neposílá, jinak by šel zneužít k volání cizích serverů.</summary>
    private static readonly string[] Services =
        ["fcm.googleapis.com", "push.apple.com", "push.services.mozilla.com", "notify.windows.com"];

    public PushSubscriptionRequestValidator()
    {
        RuleFor(x => x.Endpoint).NotEmpty().MaximumLength(1000).Must(IsPushService).WithMessage(_ => "Neznámá oznamovací služba.");
        RuleFor(x => x.P256dh).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Auth).NotEmpty().MaximumLength(100);
    }

    private static bool IsPushService(string? endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
        && Array.Exists(Services, s => uri.Host.Equals(s, StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith("." + s, StringComparison.OrdinalIgnoreCase));
}
