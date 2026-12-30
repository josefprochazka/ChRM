using System.Net;
using ChRM.Application.Common;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Options;

namespace ChRM.Infrastructure.Push;

/// <param name="Topic">Novější zpráva se stejným tématem nahradí tu, která na vypnutý telefon ještě čeká.</param>
public sealed record PushNote(string Json, bool Urgent, string? Topic);

public interface IPushTransport
{
    /// <returns>False = zařízení už oznámení nechce, odběr se má smazat.</returns>
    Task<bool> SendAsync(PushDevice device, PushNote note, (string Public, string Private) keys, CancellationToken cancellationToken);
}

/// <summary>Odeslání přes oznamovací službu prohlížeče (Apple, Google, Mozilla, Microsoft). Obsah je šifrovaný, služba ho nepřečte.</summary>
internal sealed class WebPushTransport(HttpClient http, IOptions<AppOptions> app) : IPushTransport
{
    private const int DaySeconds = 24 * 60 * 60;

    /// <summary>Kdo oznámení posílá. Služby berou jen adresu s https, na vývojářském počítači je http.</summary>
    private string Contact => app.Value.PublicBaseUrl.Replace("http://", "https://", StringComparison.OrdinalIgnoreCase);

    public async Task<bool> SendAsync(PushDevice device, PushNote note, (string Public, string Private) keys, CancellationToken cancellationToken)
    {
        using var vapid = new VapidAuthentication(keys.Public, keys.Private) { Subject = Contact };
        var subscription = new PushSubscription { Endpoint = device.Endpoint };
        subscription.SetKey(PushEncryptionKeyName.P256DH, device.P256dh);
        subscription.SetKey(PushEncryptionKeyName.Auth, device.Auth);
        var message = new PushMessage(note.Json)
        {
            TimeToLive = DaySeconds,
            Urgency = note.Urgent ? PushMessageUrgency.High : PushMessageUrgency.Normal,
            Topic = note.Topic,
        };
        try
        {
            await new PushServiceClient(http).RequestPushMessageDeliveryAsync(subscription, message, vapid, cancellationToken);
            return true;
        }
        catch (PushServiceClientException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return false;
        }
    }
}
