using System.Collections.Concurrent;
using System.Text.Json;
using ChRM.Infrastructure.Push;

namespace ChRM.IntegrationTests.Infrastructure;

/// <summary>Oznamovací služba v paměti. Adresa končící „gone“ se chová jako zařízení, které už oznámení nechce.</summary>
public sealed class FakePush : IPushTransport
{
    private readonly ConcurrentQueue<(string Endpoint, JsonElement Note)> _sent = new();

    public Task<bool> SendAsync(PushDevice device, PushNote note, (string Public, string Private) keys, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(note);
        _sent.Enqueue((device.Endpoint, JsonSerializer.Deserialize<JsonElement>(note.Json)));
        return Task.FromResult(!device.Endpoint.EndsWith("gone", StringComparison.Ordinal));
    }

    public IReadOnlyList<JsonElement> To(string endpoint) => [.. _sent.Where(s => s.Endpoint == endpoint).Select(s => s.Note)];

    public async Task<JsonElement> WaitForAsync(string endpoint, string text)
    {
        for (var i = 0; i < 100; i++)
        {
            if (To(endpoint).FirstOrDefault(n => n.GetProperty("body").GetString()!.Contains(text, StringComparison.Ordinal)) is { ValueKind: JsonValueKind.Object } note)
            {
                return note;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Oznámení „{text}“ nepřišlo.");
    }
}
