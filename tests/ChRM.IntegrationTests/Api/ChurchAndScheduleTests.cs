using System.Net;
using ChRM.Application.Churches;
using ChRM.Application.Elders;
using ChRM.Application.People;
using ChRM.Application.Platform;
using ChRM.Application.Profile;
using ChRM.Application.Schedule;
using ChRM.IntegrationTests.Infrastructure;

namespace ChRM.IntegrationTests.Api;

/// <summary>Kostely jako skupiny na Facebooku + rozpis služeb. Demo kostel „Kostel Ukázka“ má vyplněný rozpis.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class ChurchAndScheduleTests(ChrmApiFactory factory)
{
    private static readonly string[] MemberRole = ["Clen"];

    [Fact]
    public async Task New_church_gets_default_rota_and_founder_is_admin()
    {
        var (_, email) = await factory.CreateAccountAsync("Zakladatel");
        using var founder = await factory.LoginAsAsync(email);

        var created = await founder.PostJsonAsync<MyChurchDto>("/api/churches", new { name = "Sbor Test", city = "Brno" });

        Assert.Contains("Admin", created.Roles);
        var schedule = await founder.GetJsonAsync<ScheduleDto>("/api/schedule");
        Assert.True(schedule.CanSetup);
        Assert.Equal(12, schedule.Columns.Count);
        Assert.All(schedule.Days, d => Assert.Empty(d.Cells)); // prázdné neděle připravené k vyplnění
    }

    [Fact]
    public async Task Invite_link_creates_request_and_admin_approval_lets_the_person_in()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var settings = await admin.GetJsonAsync<ChurchSettingsDto>("/api/church");
        var (_, email) = await factory.CreateAccountAsync("Zadatel");
        using var applicant = await factory.LoginAsAsync(email);

        using var anonymous = factory.CreateApiClient();
        Assert.Equal("Kostel Ukázka", (await anonymous.GetJsonAsync<InviteInfoDto>($"/api/churches/invite/{settings.InviteCode}")).ChurchName);

        var join = await applicant.PostJsonAsync<JoinResultDto>($"/api/churches/invite/{settings.InviteCode}/join", new { message = "Ahoj" });
        Assert.True(join.Pending);
        Assert.Equal(HttpStatusCode.Forbidden, (await applicant.GetAsync("/api/schedule")).StatusCode);

        var requests = await admin.GetJsonAsync<List<JoinRequestDto>>("/api/church/join-requests");
        var request = requests.Single(r => r.Email == email);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/church/join-requests/{request.Id}/approve", new { })).StatusCode);

        // Po schválení je uvnitř, ale bez role nevidí nic – co uvidí, rozhodne admin.
        var me = await applicant.GetJsonAsync<MeDto>("/api/account");
        Assert.Equal("Kostel Ukázka", me.Church?.ChurchName);
        Assert.Empty(me.Church!.Permissions);
        Assert.Equal(HttpStatusCode.Forbidden, (await applicant.GetAsync("/api/schedule")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/admin/users/{me.Church.PersonId}/roles", new { roles = MemberRole })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await applicant.GetAsync("/api/schedule")).StatusCode);
    }

    [Fact]
    public async Task Applicant_can_say_that_is_me_and_admin_links_the_existing_person()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var settings = await admin.GetJsonAsync<ChurchSettingsDto>("/api/church");
        var fromRota = await admin.PostJsonAsync<PersonDetailDto>("/api/people", new { firstName = "Ondřejka", membershipStatus = "Member" });
        var (_, email) = await factory.CreateAccountAsync("Ondrejka");
        using var applicant = await factory.LoginAsAsync(email);

        var suggestions = await applicant.GetJsonAsync<List<PersonSuggestionDto>>($"/api/churches/invite/{settings.InviteCode}/suggestions?name=ondrejka");
        Assert.Contains(suggestions, s => s.PersonId == fromRota.Id && s.DisplayName == "Ondřejka");

        await applicant.PostJsonAsync<JoinResultDto>($"/api/churches/invite/{settings.InviteCode}/join", new { claimedPersonId = fromRota.Id });
        var request = (await admin.GetJsonAsync<List<JoinRequestDto>>("/api/church/join-requests")).Single(r => r.Email == email);
        Assert.Equal(fromRota.Id, request.SuggestedPerson?.PersonId);
        Assert.True(request.SuggestedPerson!.Claimed);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/church/join-requests/{request.Id}/approve", new { existingPersonId = fromRota.Id })).StatusCode);
        Assert.Equal(fromRota.Id, (await applicant.GetJsonAsync<MeDto>("/api/account")).Church?.PersonId);
    }

    [Fact]
    public async Task Only_elders_and_admin_see_elders_notes()
    {
        var (_, memberEmail) = await factory.CreateUserAsync("Clenka");
        var (_, elderEmail) = await factory.CreateUserAsync("Starsi", "Starsi");
        using var member = await factory.LoginAsAsync(memberEmail);
        using var elder = await factory.LoginAsAsync(elderEmail);

        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/elders/notes")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await elder.PostAsync("/api/elders/notes", new { meetingOn = "2026-12-01", title = "Schůze", body = "Zápis" })).StatusCode);
        Assert.Contains(await elder.GetJsonAsync<List<ElderNoteDto>>("/api/elders/notes"), n => n.Title == "Schůze");
    }

    [Fact]
    public async Task Wrong_invite_code_is_not_found()
    {
        using var anonymous = factory.CreateApiClient();

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/churches/invite/neexistuje")).StatusCode);
    }

    [Fact]
    public async Task Member_reads_the_rota_but_only_leader_edits_it()
    {
        using var member = await factory.LoginAsAsync("clen@chrm.local");
        using var leader = await factory.LoginAsAsync("vedouci@chrm.local");
        var schedule = await member.GetJsonAsync<ScheduleDto>("/api/schedule");
        Assert.False(schedule.CanEdit);
        Assert.NotEmpty(schedule.Days.SelectMany(d => d.Cells));

        var column = schedule.Columns.First(c => c.Kind == Domain.Schedule.ScheduleColumnKind.Text);
        var date = schedule.Days[^1].Date;
        var cell = new { date, columnId = column.Id, personIds = Array.Empty<Guid>(), text = "Nová píseň" };

        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsync("/api/schedule/cells", cell)).StatusCode);
        var response = await leader.PutAsync("/api/schedule/cells", cell);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Member_sees_own_duties_and_subscribes_to_calendar_without_signing_in()
    {
        using var member = await factory.LoginAsAsync("clen@chrm.local");

        var mine = await member.GetJsonAsync<MyScheduleDto>("/api/schedule/my");
        Assert.NotEmpty(mine.Duties);

        var token = await member.PostJsonAsync<CalendarTokenDto>("/api/schedule/my/calendar", new { });
        using var anonymous = factory.CreateApiClient();
        var ics = await anonymous.GetAsync($"/cal/{token.Token}.ics");
        Assert.Equal(HttpStatusCode.OK, ics.StatusCode);
        Assert.Contains("BEGIN:VEVENT", await ics.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/cal/spatny-token.ics")).StatusCode);
    }

    [Fact]
    public async Task Pasted_sheet_is_previewed_without_saving()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var text = "Datum\tKázání\tZvučení\n2030-01-06\tJan Novák\tNěkdo Neznámý\n";

        var preview = await admin.PostJsonAsync<ScheduleImportResultDto>("/api/schedule/import/paste/preview", new { text, createMissingPeople = false });

        Assert.False(preview.Committed);
        Assert.Equal(1, preview.Days);
        Assert.Contains("Někdo Neznámý", preview.UnknownNames);
        var schedule = await admin.GetJsonAsync<ScheduleDto>("/api/schedule?from=2030-01-06&to=2030-01-06");
        Assert.All(schedule.Days, d => Assert.Empty(d.Cells));
    }

    [Fact]
    public async Task Platform_overview_is_only_for_the_platform_admin()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        using var leader = await factory.LoginAsAsync("vedouci@chrm.local");

        var overview = await admin.GetJsonAsync<PlatformOverviewDto>("/api/platform/churches");
        Assert.Contains(overview.Items, c => c.Name == "Kostel Ukázka");
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.GetAsync("/api/platform/churches")).StatusCode);
    }

    [Fact]
    public async Task Ai_key_is_stored_encrypted_and_never_returned_in_full()
    {
        var (_, email) = await factory.CreateAccountAsync("Klicovy");
        using var user = await factory.LoginAsAsync(email);
        const string key = "sk-ant-api03-tajny-klic-1234567890abcd";

        var saved = await user.Http.GetAsync("/api/account");
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await user.PutAsync("/api/account/ai-key", new { key })).StatusCode);

        var body = await (await user.GetAsync("/api/account")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(key, body, StringComparison.Ordinal);
        Assert.Contains("abcd", body, StringComparison.Ordinal);
        Assert.Contains("claude", body, StringComparison.Ordinal);
    }
}
