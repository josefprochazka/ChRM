using System.Net;
using ChRM.Application.Admin;
using ChRM.Application.Profile;
using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ChRM.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class ViewAsTests(ChrmApiFactory factory)
{
    private const string Header = "X-View-As";

    private sealed record TicketDto(string Ticket);

    [Fact]
    public async Task Admin_sees_what_the_person_sees_but_changes_nothing_and_no_secrets()
    {
        var (personId, email) = await factory.CreateUserAsync("Pozorovany");
        using var person = await factory.LoginAsAsync(email);
        await person.PutAsync("/api/account/ai-key", new { key = "sk-ant-tajny-klic-cloveka" });
        await person.GetAsync("/api/account");
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        var row = (await admin.GetJsonAsync<List<AdminUserDto>>("/api/admin/users")).Single(u => u.PersonId == personId);
        Assert.NotNull(row.LastSeenAt);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/users")).StatusCode);

        var ticket = (await admin.PostJsonAsync<TicketDto>($"/api/admin/users/{personId}/view-as", new { })).Ticket;
        admin.Http.DefaultRequestHeaders.Add(Header, ticket);

        var me = await admin.GetJsonAsync<MeDto>("/api/account");
        var own = await person.GetJsonAsync<MeDto>("/api/account");
        Assert.Equal("Pozorovany", me.FirstName);
        Assert.Equal(own.Church!.Permissions.Order(), me.Church!.Permissions.Order());
        Assert.Null(me.AiKey);
        Assert.NotNull(own.AiKey);
        Assert.False(me.HasPassword);
        Assert.False(me.IsPlatformAdmin);

        // Práva má toho člověka, ne svoje; zápis a soukromé čtení neprojdou vůbec.
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/schedule/my")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/platform/churches")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/bible/plan")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsync("/api/account/password", new { newPassword = "Nove-heslo-12345" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync("/api/schedule/my/calendar")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync("/api/chat", new { text = "Cizím jménem" })).StatusCode);

        // Lístek bez přihlášeného správce nic neotevře.
        person.Http.DefaultRequestHeaders.Add(Header, ticket);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/account")).StatusCode);
        using var anonymous = factory.CreateApiClient();
        anonymous.Http.DefaultRequestHeaders.Add(Header, ticket);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/account")).StatusCode);

        var audit = await factory.WithDbAsync(await factory.GetOrganizationIdAsync(), (db, _) => db.AuditLog.CountAsync(a => a.Action == AuditAction.ViewedAs && a.TargetPersonId == personId));
        Assert.Equal(1, audit);

        // Odebraný přístup ukončí i pohled.
        admin.Http.DefaultRequestHeaders.Remove(Header);
        await admin.DeleteAsync($"/api/admin/users/{personId}/access");
        admin.Http.DefaultRequestHeaders.Add(Header, ticket);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/account")).StatusCode);
    }

    [Fact]
    public async Task Only_admin_may_view_as_someone_and_forged_ticket_is_rejected()
    {
        var (personId, _) = await factory.CreateUserAsync("Cil");
        var (_, elderEmail) = await factory.CreateUserAsync("Zvedavy", Roles.Elder);
        using var elder = await factory.LoginAsAsync(elderEmail);
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        Assert.Equal(HttpStatusCode.Forbidden, (await elder.PostAsync($"/api/admin/users/{personId}/view-as")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/admin/users/{Guid.NewGuid()}/view-as")).StatusCode);
        admin.Http.DefaultRequestHeaders.Add(Header, "podvrzeny-listek");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/account")).StatusCode);
    }

    [Fact]
    public async Task Admin_cannot_view_a_person_from_another_church()
    {
        var (_, email) = await factory.CreateAccountAsync("Cizinec");
        using var stranger = await factory.LoginAsAsync(email);
        (await stranger.PostAsync("/api/churches", new { name = $"Jiný kostel {Guid.NewGuid():N}" })).EnsureSuccessStatusCode();
        var personId = (await stranger.GetJsonAsync<MeDto>("/api/account")).Church!.PersonId;
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/admin/users/{personId}/view-as")).StatusCode);
    }
}
