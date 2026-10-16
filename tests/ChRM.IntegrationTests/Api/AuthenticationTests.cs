using System.Net;
using System.Text.RegularExpressions;
using ChRM.Application.People;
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
    public async Task Revoking_access_signs_the_person_out_immediately()
    {
        var (personId, email) = await factory.CreateUserAsync("Odchazejici");
        using var person = await factory.LoginAsAsync(email);
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/me")).StatusCode);

        var revoke = await admin.DeleteAsync($"/api/admin/users/{personId}/access");

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await person.GetAsync("/api/me")).StatusCode);

        // A znovu se nepřihlásí – není na seznamu povolených.
        using var again = factory.CreateApiClient();
        var login = await again.PostAsync("/api/auth/login", new { email, password = ChrmApiFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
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
    public async Task Invited_person_sets_a_password_with_a_one_time_link_and_signs_in()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var email = $"pozvana-{Guid.NewGuid():N}@chrm.local";
        var person = await admin.PostJsonAsync<PersonDetailDto>(
            "/api/people", new { firstName = "Lucie", lastName = "Pozvaná", email, membershipStatus = "Member" });

        var grant = await admin.PostAsync($"/api/admin/users/{person.Id}/access", new { sendInvitation = true });
        Assert.Equal(HttpStatusCode.NoContent, grant.StatusCode);

        var mail = Assert.Single(factory.Emails.Sent, m => m.To == email);
        var link = InvitationLink().Match(mail.TextBody);
        Assert.True(link.Success);
        var accept = new { userId = link.Groups["user"].Value, token = link.Groups["token"].Value, password = "Nove-Silne-Heslo-1" };

        using var invited = factory.CreateApiClient();
        var weak = await invited.PostAsync("/api/auth/accept-invitation", accept with { password = "slabe" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await invited.PostAsync("/api/auth/accept-invitation", accept)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await invited.PostAsync("/api/auth/accept-invitation", accept)).StatusCode); // odkaz platí jen jednou

        await invited.LoginAsync(email, accept.password);
        Assert.Equal(HttpStatusCode.OK, (await invited.GetAsync("/api/me")).StatusCode);
    }

    [GeneratedRegex(@"accept-invitation\?userId=(?<user>[0-9a-f-]+)&token=(?<token>[A-Za-z0-9_\-]+)")]
    private static partial Regex InvitationLink();
}
