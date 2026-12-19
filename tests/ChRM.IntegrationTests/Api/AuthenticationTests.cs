using System.Net;
using System.Text.RegularExpressions;
using ChRM.Application.Admin;
using ChRM.Application.People;
using ChRM.Application.Profile;
using ChRM.IntegrationTests.Infrastructure;

namespace ChRM.IntegrationTests.Api;

[Collection(ApiTestGroup.Name)]
public sealed partial class AuthenticationTests(ChrmApiFactory factory)
{
    [Fact]
    public async Task Unknown_email_cannot_sign_in()
    {
        using var client = factory.CreateApiClient();

        var response = await client.PostAsync("/api/auth/login", new { email = "nikdo@chrm.local", password = ChrmApiFactory.Password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Request_without_antiforgery_token_is_rejected()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        var response = await admin.Http.PostAsync("/api/service-types", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Registration_requires_confirmed_email_and_the_link_signs_in()
    {
        using var client = factory.CreateApiClient();
        var email = $"novy-{Guid.NewGuid():N}@chrm.local";
        var register = new { firstName = "Nový", lastName = "Člověk", email, password = "dlouhe-heslo-1", language = "cs" };

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/auth/register", register with { password = "kratke" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/register", register)).StatusCode);

        var login = await client.PostAsync("/api/auth/login", new { email, password = register.password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Contains("email-not-confirmed", await login.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var link = factory.Emails.Sent.Where(m => m.To == email).Select(m => ConfirmLink().Match(m.TextBody)).First(m => m.Success);
        Assert.True(link.Success);
        var confirm = await client.PostAsync("/api/auth/confirm-email", new { userId = link.Groups["user"].Value, token = link.Groups["token"].Value });
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        await client.RefreshCsrfAsync();
        var me = await client.GetJsonAsync<MeDto>("/api/account");
        Assert.Equal("Nový", me.FirstName);
        Assert.Null(me.Church); // zatím v žádném kostele
    }

    [Fact]
    public async Task Registering_an_existing_email_does_not_reveal_the_account()
    {
        using var client = factory.CreateApiClient();

        var response = await client.PostAsync(
            "/api/auth/register", new { firstName = "Kdokoli", email = "clen@chrm.local", password = "dlouhe-heslo-1" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(factory.Emails.Sent, m => m.To == "clen@chrm.local" && m.Subject.Contains("už máš", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Revoking_access_removes_the_church_immediately()
    {
        var (personId, email) = await factory.CreateUserAsync("Odchazejici");
        using var person = await factory.LoginAsAsync(email);
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/schedule")).StatusCode);

        var revoke = await admin.DeleteAsync($"/api/admin/users/{personId}/access");

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/schedule")).StatusCode);
        Assert.Null((await person.GetJsonAsync<MeDto>("/api/account")).Church);
    }

    [Fact]
    public async Task Account_is_locked_after_five_failed_attempts()
    {
        var (_, email) = await factory.CreateUserAsync("Zapomnetlivy");
        using var client = factory.CreateApiClient();

        for (var i = 0; i < 5; i++)
        {
            await client.PostAsync("/api/auth/login", new { email, password = "spatne-heslo" });
        }

        var correct = await client.PostAsync("/api/auth/login", new { email, password = ChrmApiFactory.Password });

        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
        Assert.Contains("zamčený", await correct.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invited_person_registers_and_is_in_the_church_right_away()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var email = $"pozvana-{Guid.NewGuid():N}@chrm.local";
        var person = await admin.PostJsonAsync<PersonDetailDto>(
            "/api/people", new { firstName = "Lucie", lastName = "Pozvaná", email, membershipStatus = "Member" });

        var grant = await admin.PostJsonAsync<GrantAccessResultDto>($"/api/admin/users/{person.Id}/access", new { sendInvitation = true });
        Assert.True(grant.InvitationSent);
        Assert.False(grant.AccountLinked);
        Assert.Contains(factory.Emails.Sent, m => m.To == email && m.TextBody.Contains("/register?email=", StringComparison.Ordinal));

        using var invited = factory.CreateApiClient();
        await invited.PostAsync("/api/auth/register", new { firstName = "Lucie", email, password = "dlouhe-heslo-1" });
        var link = factory.Emails.Sent.Where(m => m.To == email).Select(m => ConfirmLink().Match(m.TextBody)).First(m => m.Success);
        await invited.PostAsync("/api/auth/confirm-email", new { userId = link.Groups["user"].Value, token = link.Groups["token"].Value });

        var me = await invited.GetJsonAsync<MeDto>("/api/account");
        Assert.Equal("Kostel Ukázka", me.Church?.ChurchName);
        Assert.Equal(person.Id, me.Church?.PersonId);
    }

    [Fact]
    public async Task Existing_account_is_linked_when_access_is_granted()
    {
        var (_, email) = await factory.CreateAccountAsync("Existujici");
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var person = await admin.PostJsonAsync<PersonDetailDto>(
            "/api/people", new { firstName = "Existující", email, membershipStatus = "Member" });

        var grant = await admin.PostJsonAsync<GrantAccessResultDto>($"/api/admin/users/{person.Id}/access", new { sendInvitation = false });

        Assert.True(grant.AccountLinked);
        using var user = await factory.LoginAsAsync(email);
        Assert.Equal("Kostel Ukázka", (await user.GetJsonAsync<MeDto>("/api/account")).Church?.ChurchName);
    }

    [GeneratedRegex(@"confirm-email\?userId=(?<user>[0-9a-f-]+)&token=(?<token>[A-Za-z0-9_\-]+)")]
    private static partial Regex ConfirmLink();
}
