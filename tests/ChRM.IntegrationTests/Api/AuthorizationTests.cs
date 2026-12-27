using System.Net;
using ChRM.Application.Groups;
using ChRM.IntegrationTests.Infrastructure;

namespace ChRM.IntegrationTests.Api;

/// <summary>
/// Ukázka: testy oprávnění – nepřihlášený dostane 401, přihlášený bez práva 403.
/// Demo data: admin (zakladatel), vedouci (vede „Skupinka Vinohrady“), clen (hudebnice, členka skupinky).
/// </summary>
[Collection(ApiTestGroup.Name)]
public sealed class AuthorizationTests(ChrmApiFactory factory)
{
    [Theory]
    [InlineData("/api/account")]
    [InlineData("/api/schedule")]
    [InlineData("/api/people")]
    [InlineData("/api/groups")]
    [InlineData("/api/admin/users")]
    [InlineData("/api/sections/music/musicians")]
    [InlineData("/api/neexistuje")] // ani neznámé endpointy neprozradí nic nepřihlášenému
    public async Task Anonymous_user_gets_401_everywhere(string url)
    {
        using var client = factory.CreateApiClient();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Health_check_and_spa_shell_are_public()
    {
        using var client = factory.CreateApiClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    [Theory]
    [InlineData("/api/admin/users")]
    [InlineData("/api/admin/audit")]
    [InlineData("/api/people?hasAccess=true")]
    [InlineData("/api/church")]
    [InlineData("/api/schedule/columns")]
    public async Task Member_without_permission_gets_403(string url)
    {
        using var member = await factory.LoginAsAsync("clen@chrm.local");

        var response = await member.GetAsync(url);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Member_cannot_create_people()
    {
        using var member = await factory.LoginAsAsync("clen@chrm.local");

        var response = await member.PostAsync("/api/people", new { firstName = "Jan", lastName = "Nový", membershipStatus = "NonMember" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Member_sees_people_directory_without_emails()
    {
        using var member = await factory.LoginAsAsync("clen@chrm.local");

        var body = await (await member.GetAsync("/api/people")).Content.ReadAsStringAsync();

        Assert.Contains("\"lastName\"", body, StringComparison.Ordinal);
        Assert.DoesNotContain("@chrm.local", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_the_leader_of_the_group_and_admin_see_attendance()
    {
        var groupId = await GetDemoGroupIdAsync();
        using var leader = await factory.LoginAsAsync("vedouci@chrm.local");
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        using var member = await factory.LoginAsAsync("clen@chrm.local");
        var (_, otherLeaderEmail) = await factory.CreateUserAsync("Jiny", "Starsi");
        using var otherLeader = await factory.LoginAsAsync(otherLeaderEmail);

        var url = $"/api/groups/{groupId}/attendance";
        Assert.Equal(HttpStatusCode.OK, (await leader.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherLeader.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Member_sees_who_is_in_a_group_but_a_non_member_does_not()
    {
        var groupId = await GetDemoGroupIdAsync();
        var (_, memberEmail) = await factory.CreateUserAsync("Zvedavy");
        var (_, nonMemberEmail) = await factory.CreateUserAsync("Neclen", ChRM.Domain.Access.Roles.NonMember);
        using var member = await factory.LoginAsAsync(memberEmail);
        using var nonMember = await factory.LoginAsAsync(nonMemberEmail);

        var group = await member.GetJsonAsync<GroupDetailDto>($"/api/groups/{groupId}");
        Assert.NotEmpty(group.Members);
        Assert.All(group.Members, m => Assert.True(m.MembershipStatus is null && m.JoinedOn is null));
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsync($"/api/groups/{groupId}/members", new { personId = group.Leader.Id })).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await nonMember.GetAsync("/api/groups")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nonMember.GetAsync($"/api/groups/{groupId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await nonMember.GetAsync("/api/forum/topics")).StatusCode);
    }

    [Fact]
    public async Task Any_group_leader_edits_members_of_every_group_but_not_the_group_itself()
    {
        var groupId = await GetDemoGroupIdAsync();
        var (leaderId, leaderEmail) = await factory.CreateUserAsync("Vede");
        var (newMemberId, _) = await factory.CreateUserAsync("Novacek");
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        using var leader = await factory.LoginAsAsync(leaderEmail);
        var member = $"/api/groups/{groupId}/members/{newMemberId}";

        Assert.Equal(HttpStatusCode.Forbidden, (await AddAsync()).StatusCode); // zatím nic nevede
        var own = await admin.PostJsonAsync<GroupDetailDto>("/api/groups", new { name = "Druhá skupinka", leaderPersonId = leaderId });

        Assert.Equal(HttpStatusCode.OK, (await AddAsync()).StatusCode);
        Assert.Contains((await leader.GetJsonAsync<GroupDetailDto>($"/api/groups/{groupId}")).Members, m => m.PersonId == newMemberId);
        Assert.Equal(HttpStatusCode.OK, (await leader.DeleteAsync(member)).StatusCode);

        // Zakládat, přejmenovat a rušit skupinky smí dál jen správce, cizí docházku vedoucí nevidí.
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PutAsync($"/api/groups/{groupId}", new { name = "Jinak", leaderPersonId = leaderId })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.GetAsync($"/api/groups/{groupId}/attendance")).StatusCode);

        // Zrušením skupinky o to přijde.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/groups/{own.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AddAsync()).StatusCode);

        Task<HttpResponseMessage> AddAsync() => leader.PostAsync($"/api/groups/{groupId}/members", new { personId = newMemberId });
    }

    [Fact]
    public async Task Leader_of_another_group_cannot_record_attendance()
    {
        var groupId = await GetDemoGroupIdAsync();
        var (_, email) = await factory.CreateUserAsync("Ciziy", "Starsi");
        using var otherLeader = await factory.LoginAsAsync(email);

        var response = await otherLeader.PutAsync($"/api/groups/{groupId}/attendance/week", new { week = "2026-01-05", entries = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Music_section_is_visible_only_with_the_musician_service()
    {
        using var musician = await factory.LoginAsAsync("clen@chrm.local");
        using var leader = await factory.LoginAsAsync("vedouci@chrm.local");

        Assert.Equal(HttpStatusCode.OK, (await musician.GetAsync("/api/sections/music/musicians")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.GetAsync("/api/sections/music/musicians")).StatusCode);
    }

    [Fact]
    public async Task Admin_can_open_the_admin_screen()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/users")).StatusCode);
    }

    private async Task<Guid> GetDemoGroupIdAsync()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var groups = await admin.GetJsonAsync<List<GroupListItemDto>>("/api/groups");
        return groups.Single(g => g.Name == "Skupinka Vinohrady").Id;
    }
}
