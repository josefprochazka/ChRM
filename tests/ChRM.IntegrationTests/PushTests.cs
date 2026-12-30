using System.Net;
using ChRM.Application.Chat;
using ChRM.Application.Push;
using ChRM.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ChRM.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class PushTests(ChrmApiFactory factory)
{
    private static PushSubscriptionRequest Device(string name) => new($"https://fcm.googleapis.com/fcm/send/{name}", "klic", "tajne");

    [Fact]
    public async Task New_message_reaches_only_people_who_turned_it_on_and_have_not_read_it()
    {
        var (markedId, markedEmail) = await factory.CreateUserAsync("Pushoznaceny");
        var (_, readerEmail) = await factory.CreateUserAsync("Pushctenar");
        var (_, authorEmail) = await factory.CreateUserAsync("Pushautor");
        using var marked = await factory.LoginAsAsync(markedEmail);
        using var reader = await factory.LoginAsAsync(readerEmail);
        using var author = await factory.LoginAsAsync(authorEmail);
        foreach (var (client, name) in new[] { (marked, "oznaceny"), (reader, "ctenar"), (author, "autor"), (marked, "stary-gone") })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/push/subscribe", Device(name))).StatusCode);
        }

        await author.PostAsync("/api/chat", new { body = $"Ahoj @[{markedId}], první" });
        // Čtenář má chat otevřený, takže zprávu vidí dřív, než se oznámení pošle.
        var last = (await reader.GetJsonAsync<ChatPageDto>("/api/chat")).Messages[^1];
        await reader.PostAsync("/api/chat/seen", new ChatSeenRequest(false, last.CreatedAt));

        var note = await factory.Push.WaitForAsync(Device("oznaceny").Endpoint, "první");
        Assert.Equal("Pushautor Testovací ti píše", note.GetProperty("title").GetString());
        Assert.Equal("Ahoj @Pushoznaceny Testovací, první", note.GetProperty("body").GetString());
        Assert.Equal("/forum", note.GetProperty("url").GetString());
        Assert.Equal((await marked.GetJsonAsync<ChatUnreadDto>("/api/chat/unread")).Common.Count, note.GetProperty("unread").GetInt32());

        await author.PostAsync("/api/chat/bible", new { body = "Druhá pro všechny" });
        var second = await factory.Push.WaitForAsync(Device("ctenar").Endpoint, "Druhá");
        Assert.Equal(("Čtení Bible", "/reading/chat"), (second.GetProperty("title").GetString(), second.GetProperty("url").GetString()));
        Assert.Single(factory.Push.To(Device("ctenar").Endpoint));
        Assert.Empty(factory.Push.To(Device("autor").Endpoint));

        // Zařízení, které oznámení odmítlo, se samo smazalo.
        Assert.Single(factory.Push.To(Device("stary-gone").Endpoint));
        Assert.False(await factory.WithDbAsync(null, (db, _) => db.PushDevices.AnyAsync(d => d.Endpoint.EndsWith("stary-gone"))));

        // Po vypnutí nic nechodí.
        await marked.PostAsync("/api/push/unsubscribe", new PushUnsubscribeRequest(Device("oznaceny").Endpoint));
        var before = factory.Push.To(Device("oznaceny").Endpoint).Count;
        await author.PostAsync("/api/chat/bible", new { body = "Třetí" });
        await factory.Push.WaitForAsync(Device("ctenar").Endpoint, "Třetí");
        Assert.Equal(before, factory.Push.To(Device("oznaceny").Endpoint).Count);
    }

    [Fact]
    public async Task Password_change_turns_notifications_off_on_all_devices()
    {
        var (_, email) = await factory.CreateUserAsync("Pushheslo");
        using var client = await factory.LoginAsAsync(email);
        await client.PostAsync("/api/push/subscribe", Device("ztraceny"));
        var endpoint = Device("ztraceny").Endpoint;
        Assert.Equal(1, await factory.WithDbAsync(null, (db, _) => db.PushDevices.CountAsync(d => d.Endpoint == endpoint)));

        var change = await client.PutAsync("/api/account/password", new { currentPassword = ChrmApiFactory.Password, newPassword = "Nove-heslo-456" });
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(0, await factory.WithDbAsync(null, (db, _) => db.PushDevices.CountAsync(d => d.Endpoint == endpoint)));
    }

    [Theory]
    [InlineData("http://fcm.googleapis.com/x")]
    [InlineData("https://127.0.0.1/x")]
    [InlineData("https://evil-fcm.googleapis.com.example.org/x")]
    [InlineData("https://fcm.googleapis.com:8443/x")]
    public async Task Server_sends_only_to_known_push_services(string endpoint)
    {
        using var client = await factory.LoginAsAsync("clen@chrm.local");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/push/subscribe", new PushSubscriptionRequest(endpoint, "k", "a"))).StatusCode);
    }

    [Fact]
    public async Task Server_key_is_stable_and_anonymous_cannot_subscribe()
    {
        using var client = await factory.LoginAsAsync("clen@chrm.local");
        var key = (await client.GetJsonAsync<PushKeyDto>("/api/push/key")).PublicKey;
        Assert.Equal(87, key.Length);
        Assert.Equal(key, (await client.GetJsonAsync<PushKeyDto>("/api/push/key")).PublicKey);

        using var anonymous = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/push/key")).StatusCode);
    }
}
