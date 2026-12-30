using System.Net;
using ChRM.Application.Churches;
using ChRM.Application.Elders;
using ChRM.Application.Chat;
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
    private static readonly string[] MusicianRole = ["Hudebnik"];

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
        Assert.Contains(await elder.GetJsonAsync<List<ElderNoteListItemDto>>("/api/elders/notes"), n => n.Title == "Schůze");
    }

    [Fact]
    public async Task Elders_note_saves_as_you_type_and_never_overwrites_someone_elses_change()
    {
        var (_, elderEmail) = await factory.CreateUserAsync("Zapisovatel", "Starsi");
        using var elder = await factory.LoginAsAsync(elderEmail);
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        using var member = await factory.LoginAsAsync("clen@chrm.local");
        var url = $"/api/elders/notes/{(await elder.PostJsonAsync<SongId>("/api/elders/notes", new { meetingOn = "2026-12-01", title = "Dokument", body = "{}" })).Id}";
        var longBody = "{\"type\":\"doc\",\"content\":\"" + new string('ž', 100_000) + "\"}";

        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(elder, longBody, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(elder, longBody + "konec", 1)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(admin, "přepsáno", 1)).StatusCode);

        var note = await admin.GetJsonAsync<ElderNoteDto>(url);
        Assert.Equal((longBody + "konec", 2), (note.Body, note.Revision));
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(url)).StatusCode);

        Task<HttpResponseMessage> SaveAsync(ApiClient client, string body, int revision) =>
            client.PutAsync(url, new { meetingOn = "2026-12-01", title = "Dokument", body, revision });
    }

    [Fact]
    public async Task Everyone_in_church_writes_to_the_chat_but_deletes_only_own_messages()
    {
        var (authorId, authorEmail) = await factory.CreateUserAsync("Autor");
        var (_, otherEmail) = await factory.CreateUserAsync("Jiny");
        using var author = await factory.LoginAsAsync(authorEmail);
        using var other = await factory.LoginAsAsync(otherEmail);
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        Assert.Equal(HttpStatusCode.Created, (await author.PostAsync("/api/chat", new { body = "Ahoj 😊" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await other.PostAsync("/api/chat", new { body = "Nazdar" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsync("/api/chat", new { body = " " })).StatusCode);

        // Od nejstarší po nejnovější; starší stránka končí před danou zprávou.
        var messages = (await other.GetJsonAsync<ChatPageDto>("/api/chat")).Messages;
        var (first, second) = (messages[^2], messages[^1]);
        Assert.Equal(("Ahoj 😊", "Nazdar"), (first.Body, second.Body));
        var older = await other.GetJsonAsync<ChatPageDto>($"/api/chat?before={Uri.EscapeDataString(second.CreatedAt.ToString("O"))}");
        Assert.Equal(first.Id, older.Messages[^1].Id);

        // Přezdívka se ostatním ukáže, a když si to člověk vypne, vidí zase jméno.
        Assert.Equal(HttpStatusCode.NoContent, (await author.PutAsync("/api/me/nickname", new { nickname = "Babu, Bára", showNickname = true })).StatusCode);
        Assert.Equal("Babu", (await AuthorAsync()).ShownAs);
        Assert.Equal(HttpStatusCode.NoContent, (await author.PutAsync("/api/me/nickname", new { nickname = "Babu, Bára", showNickname = false })).StatusCode);
        Assert.Null((await AuthorAsync()).ShownAs);
        Assert.Equal("Babu, Bára", (await admin.GetJsonAsync<List<ChRM.Application.Admin.AdminUserDto>>("/api/admin/users")).Single(u => u.PersonId == authorId).Nickname);

        Assert.Equal(HttpStatusCode.Forbidden, (await author.DeleteAsync($"/api/chat/{second.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await other.DeleteAsync($"/api/chat/{second.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/chat/{first.Id}")).StatusCode);
        Assert.DoesNotContain((await other.GetJsonAsync<ChatPageDto>("/api/chat")).Messages, m => m.Author.Id == authorId);

        async Task<PersonRefDto> AuthorAsync() =>
            (await other.GetJsonAsync<ChatPageDto>("/api/chat")).Messages.Single(m => m.Id == first.Id).Author;
    }

    [Fact]
    public async Task Bible_chat_is_shared_in_the_church_and_separate_from_the_common_one()
    {
        var (authorId, authorEmail) = await factory.CreateUserAsync("Ctenar");
        var (_, otherEmail) = await factory.CreateUserAsync("Spoluctenar");
        using var author = await factory.LoginAsAsync(authorEmail);
        using var other = await factory.LoginAsAsync(otherEmail);
        Task<HttpResponseMessage> Send(string body, string translation, params string[] passages) =>
            author.PostAsync("/api/chat/bible", new { body, passages, translation });
        Task<ChatPageDto> Read(string query = "") => other.GetJsonAsync<ChatPageDto>("/api/chat/bible" + query);

        Assert.Equal(HttpStatusCode.Created, (await Send("K verši", "csp", "PSA.51:21")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send("K desítce", "ces_bible", "PSA.5", "JHN.3:16")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send("Jen tak", "ces_bible")).StatusCode);
        // Verš, který ve zvolené Bibli není, a moc míst najednou.
        Assert.Equal(HttpStatusCode.NotFound, (await Send("Mimo", "eng_kjv", "PSA.51:21")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("Moc", "csp", "PSA.1", "PSA.2", "PSA.3", "PSA.4", "PSA.5", "PSA.6")).StatusCode);

        var messages = (await Read()).Messages.Where(m => m.Author.Id == authorId).ToList();
        Assert.Equal(["K verši", "K desítce", "Jen tak"], messages.Select(m => m.Body));
        Assert.Equal(("csp", "PSA.51:21"), (messages[0].Translation, Assert.Single(messages[0].Passages)));
        Assert.Empty(messages[2].Passages);
        Assert.Equal("K verši", Assert.Single((await Read("?chapter=PSA.51")).Messages).Body);
        Assert.Equal("K desítce", Assert.Single((await Read("?chapter=PSA.5")).Messages).Body);
        Assert.DoesNotContain((await other.GetJsonAsync<ChatPageDto>("/api/chat")).Messages, m => m.Body == "Jen tak");

        // Jiný kostel nic nevidí.
        var (_, founderEmail) = await factory.CreateAccountAsync("Odjinud");
        using var founder = await factory.LoginAsAsync(founderEmail);
        await founder.PostJsonAsync<MyChurchDto>("/api/churches", new { name = "Jiný sbor", city = "Brno" });
        Assert.Empty((await founder.GetJsonAsync<ChatPageDto>("/api/chat/bible")).Messages);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync($"/api/chat/{messages[0].Id}")).StatusCode);
    }

    [Fact]
    public async Task Mentioned_person_sees_unread_messages_until_the_chat_is_opened()
    {
        var (markedId, markedEmail) = await factory.CreateUserAsync("Oznaceny");
        var (_, authorEmail) = await factory.CreateUserAsync("Oznacujici");
        using var marked = await factory.LoginAsAsync(markedEmail);
        using var author = await factory.LoginAsAsync(authorEmail);
        static Task<ChatUnreadDto> Unread(ApiClient who) => who.GetJsonAsync<ChatUnreadDto>("/api/chat/unread");
        var before = await Unread(marked);

        Assert.Contains(await author.GetJsonAsync<List<PersonRefDto>>("/api/chat/people"), p => p.Id == markedId);
        var stranger = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await author.PostAsync("/api/chat/bible", new { body = $"Mrkni @[{markedId}] a @[{stranger}]" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await author.PostAsync("/api/chat/bible", new { body = "Bez označení" })).StatusCode);

        var after = await Unread(marked);
        Assert.Equal((before.Bible.Count + 2, before.Bible.Mentions + 1, before.Common.Count), (after.Bible.Count, after.Bible.Mentions, after.Common.Count));
        Assert.Equal(0, (await Unread(author)).Bible.Mentions);

        var messages = (await marked.GetJsonAsync<ChatPageDto>("/api/chat/bible")).Messages;
        Assert.Equal(markedId, Assert.Single(messages[^2].Mentions).Id);
        Assert.Equal(HttpStatusCode.NoContent, (await marked.PostAsync("/api/chat/seen", new ChatSeenRequest(true, messages[^2].CreatedAt))).StatusCode);
        Assert.Equal(new UnreadDto(1, 0), (await Unread(marked)).Bible);
        Assert.Equal(HttpStatusCode.NoContent, (await marked.PostAsync("/api/chat/seen", new ChatSeenRequest(true, messages[^1].CreatedAt))).StatusCode);
        // Starší čas (opožděné druhé okno) přečtené nevrátí.
        await marked.PostAsync("/api/chat/seen", new ChatSeenRequest(true, messages[^2].CreatedAt));
        Assert.Equal(new UnreadDto(0, 0), (await Unread(marked)).Bible);
    }

    [Fact]
    public async Task Person_without_a_role_can_mention_only_people_who_already_write()
    {
        var (silentId, _) = await factory.CreateUserAsync("Mlcici");
        var (_, newEmail) = await factory.CreateUserAsync("Novacek", ChRM.Domain.Access.Roles.NonMember);
        using var newcomer = await factory.LoginAsAsync(newEmail);

        Assert.DoesNotContain(await newcomer.GetJsonAsync<List<PersonRefDto>>("/api/chat/people"), p => p.Id == silentId);
        await newcomer.PostAsync("/api/chat", new { body = $"Ahoj @[{silentId}]" });
        Assert.Empty((await newcomer.GetJsonAsync<ChatPageDto>("/api/chat")).Messages[^1].Mentions);
    }

    [Fact]
    public async Task Confirmed_roles_stay_confirmed_for_the_account()
    {
        var (_, email) = await factory.CreateUserAsync("Mavsechno");
        using var person = await factory.LoginAsAsync(email);

        Assert.False((await person.GetJsonAsync<MeDto>("/api/account")).Church!.RolesChecked);
        Assert.Equal(HttpStatusCode.NoContent, (await person.PostAsync("/api/me/roles-checked")).StatusCode);
        Assert.True((await person.GetJsonAsync<MeDto>("/api/account")).Church!.RolesChecked);
    }

    [Fact]
    public async Task Wrong_invite_code_is_not_found()
    {
        using var anonymous = factory.CreateApiClient();

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/churches/invite/neexistuje")).StatusCode);
    }

    [Fact]
    public async Task Member_reads_the_rota_but_only_leader_and_musician_edit_it()
    {
        var (_, memberEmail) = await factory.CreateUserAsync("Jenctu", "Clen");
        using var member = await factory.LoginAsAsync(memberEmail);
        using var musician = await factory.LoginAsAsync("clen@chrm.local"); // ukázkový člen je i hudebník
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

        // Hudebník upravuje celou tabulku, ne jen kapely.
        Assert.True((await musician.GetJsonAsync<ScheduleDto>("/api/schedule")).CanEdit);
        Assert.Equal(HttpStatusCode.OK, (await musician.PutAsync("/api/schedule/cells", cell)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await musician.PutAsync("/api/schedule/days", new { date, title = "Zkouška", note = (string?)null })).StatusCode);
    }

    [Fact]
    public async Task Recorded_songs_fill_the_rota_and_follow_every_change()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var ids = new List<Guid>();
        foreach (var name in new[] { "Rozpis 1", "Rozpis 2", "Rozpis 3", "Rozpis 4" })
        {
            ids.Add((await admin.PostJsonAsync<SongId>("/api/songs", new { name })).Id);
        }

        var url = "/api/schedule?from=2031-03-02&to=2031-03-02";
        var columns = (await admin.GetJsonAsync<ScheduleDto>(url)).Columns;
        // První tři textové sloupce výchozí sady: první píseň, druhá píseň, písně po kázání (název podle jazyka).
        var songColumns = columns.Where(c => c.Kind == Domain.Schedule.ScheduleColumnKind.Text).Take(3).Select(c => c.Id).ToArray();

        // Bez zapsaných písní jde do buňky psát volně.
        Assert.Equal(HttpStatusCode.OK, (await WriteCellAsync("Plán")).StatusCode);
        Assert.Equal("Plán||", await SongsInRotaAsync());

        await RecordAsync(ids[0], ids[1], ids[2], ids[3]);
        Assert.Equal("Rozpis 1|Rozpis 2|Rozpis 3, Rozpis 4", await SongsInRotaAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteCellAsync("Jiná")).StatusCode);

        await RecordAsync(ids[3], ids[0]);
        Assert.Equal("Rozpis 4|Rozpis 1|", await SongsInRotaAsync());

        // Import ze sheetu zapsané písně nepřebije.
        var preview = await admin.PostJsonAsync<ScheduleImportResultDto>(
            "/api/schedule/import/paste/preview", new { text = $"Datum\t{columns.Single(c => c.Id == songColumns[0]).Name}\n2031-03-02\tJiná\n", createMissingPeople = false });
        Assert.Equal((0, 0), (preview.FilledCells, preview.Changes.Count));

        async Task RecordAsync(params Guid[] songIds) => Assert.Equal(
            HttpStatusCode.NoContent, (await admin.PutAsync("/api/songs/plays", new { date = "2031-03-02", songIds })).StatusCode);

        Task<HttpResponseMessage> WriteCellAsync(string text) =>
            admin.PutAsync("/api/schedule/cells", new { date = "2031-03-02", columnId = songColumns[0], personIds = Array.Empty<Guid>(), text });

        async Task<string> SongsInRotaAsync()
        {
            var day = Assert.Single((await admin.GetJsonAsync<ScheduleDto>(url)).Days);
            return string.Join('|', songColumns.Select(id => day.Cells.SingleOrDefault(c => c.ColumnId == id)?.Text));
        }
    }

    private sealed record SongId(Guid Id);

    [Fact]
    public async Task Whole_band_serves_when_its_leader_is_on_the_rota()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var (leaderId, _) = await factory.CreateUserAsync("Kapelnik");
        var (memberId, memberEmail) = await factory.CreateUserAsync("Basak");
        using var member = await factory.LoginAsAsync(memberEmail);
        var band = await admin.PostJsonAsync<SongId>("/api/bands", new { name = "Kapela Test" });
        await SetMemberAsync(leaderId, false);
        await SetMemberAsync(memberId, false);
        var schedule = await admin.GetJsonAsync<ScheduleDto>("/api/schedule");
        var column = schedule.Columns.Single(c => c.Name is "Vedoucí kapely" or "Worship leader");
        var sermon = schedule.Columns.Single(c => c.Name is "Kázání" or "Sermon");
        var date = schedule.Days[^8].Date;
        await PutAsync(column.Id, leaderId);
        await PutAsync(sermon.Id, leaderId);

        // Dokud kapela nemá určeného vedoucího, zastupuje ji kdokoli z ní. Jiný sloupec (kázání) se kapely netýká.
        var duty = Assert.Single(await DutiesAsync());
        Assert.Equal((date, column.Id, "Kapela Test"), (duty.Date, duty.ColumnId, duty.Band));
        Assert.Equal(leaderId, Assert.Single(duty.With).Id);
        Assert.Contains(leaderId, (await member.GetJsonAsync<ScheduleDto>("/api/schedule")).MyBands.LeaderIds);

        // S určeným vedoucím platí jen on.
        await SetMemberAsync(memberId, true);
        Assert.Empty(await DutiesAsync());
        await SetMemberAsync(leaderId, true);
        Assert.Single(await DutiesAsync());

        // Kdo je zapsaný sám, má službu jen jednou.
        await PutAsync(column.Id, leaderId, memberId);
        Assert.Null(Assert.Single(await DutiesAsync()).Band);

        async Task<IReadOnlyList<MyDutyDto>> DutiesAsync() => (await member.GetJsonAsync<MyScheduleDto>("/api/schedule/my")).Duties;

        async Task SetMemberAsync(Guid personId, bool isLeader) => Assert.Equal(
            HttpStatusCode.NoContent,
            (await admin.PutAsync($"/api/bands/{band.Id}/members/{personId}", new { instrument = (string?)null, isLeader })).StatusCode);

        async Task PutAsync(Guid columnId, params Guid[] personIds) => Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PutAsync("/api/schedule/cells", new { date, columnId, personIds, text = (string?)null })).StatusCode);
    }

    [Fact]
    public async Task Bands_rotate_forever_and_two_sundays_can_be_swapped()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var (musicianId, musicianEmail) = await factory.CreateUserAsync("Stridava");
        Assert.True((await admin.PutAsync($"/api/admin/users/{musicianId}/roles", new { roles = MusicianRole })).IsSuccessStatusCode);
        using var musician = await factory.LoginAsAsync(musicianEmail);
        var bands = new List<Guid>();
        foreach (var letter in "ABC")
        {
            bands.Add((await admin.PostJsonAsync<SongId>("/api/bands", new { name = $"Střídání {letter}" })).Id);
        }

        Assert.True((await admin.PutAsync($"/api/bands/{bands[1]}/members/{musicianId}", new { instrument = (string?)null, isLeader = false })).IsSuccessStatusCode);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var start = today.AddDays(7 - (int)today.DayOfWeek).AddDays(7 * 10);
        DateOnly Week(int index) => start.AddDays(7 * index);

        // Střídání plánuje i hudebník, běžný člen ne; začíná nedělí.
        var (_, memberEmail) = await factory.CreateUserAsync("Nehraje", "Clen");
        using var member = await factory.LoginAsAsync(memberEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await SetAsync(member, start, bands)).StatusCode);
        Assert.False((await SetAsync(musician, start.AddDays(1), bands)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SetAsync(musician, start, bands)).StatusCode);
        Assert.Equal("-ABCAB", await RotaAsync());

        // Celá kapela má službu, i když v buňce nic zapsaného není.
        var duties = (await musician.GetJsonAsync<MyScheduleDto>("/api/schedule/my")).Duties;
        Assert.Contains(duties, d => d.Date == Week(1) && d.Band == "Střídání B");
        Assert.DoesNotContain(duties, d => d.Date == Week(0));

        // Hudebník prohodí dvě neděle, zbytek běží dál; prohodit zpátky jde taky.
        Assert.Equal(HttpStatusCode.OK, (await SwapAsync(0, 1)).StatusCode);
        Assert.Equal("-BACAB", await RotaAsync());
        Assert.Equal(HttpStatusCode.OK, (await SwapAsync(1, 0)).StatusCode);
        Assert.Equal("-ABCAB", await RotaAsync());
        Assert.False((await SwapAsync(0, 3)).IsSuccessStatusCode);

        // Ruční zápis (i od hudebníka) má přednost a pořadí ostatních neposune.
        var current = await admin.GetJsonAsync<ScheduleDto>("/api/schedule");
        var column = current.Columns.Single(c => c.Name is "Vedoucí kapely" or "Worship leader");
        Assert.Equal(column.Id, current.BandColumnId);
        await WriteAsync("Host");
        Assert.Equal("-ABtAB", await RotaAsync());
        Assert.False((await SwapAsync(1, 2)).IsSuccessStatusCode);
        await WriteAsync(null);
        Assert.Equal("-ABCAB", await RotaAsync());

        // Kapela končí: nové střídání od třetí neděle, dřívější zůstanou; dokud má neděli před sebou, smazat nejde.
        Assert.Equal(HttpStatusCode.OK, (await SetAsync(admin, Week(2), [bands[2], bands[1]])).StatusCode);
        Assert.Equal("-ABCBC", await RotaAsync());
        Assert.False((await admin.DeleteAsync($"/api/bands/{bands[0]}")).IsSuccessStatusCode);

        // Ukončení střídání = prázdné pořadí.
        Assert.Equal(HttpStatusCode.OK, (await SetAsync(admin, start, [])).StatusCode);
        Assert.Equal("------", await RotaAsync());
        Assert.True((await admin.DeleteAsync($"/api/bands/{bands[0]}")).IsSuccessStatusCode);

        Task<HttpResponseMessage> SetAsync(ApiClient client, DateOnly from, IReadOnlyList<Guid> bandIds) =>
            client.PutAsync("/api/bands/rotation", new { startsOn = from, bandIds });

        Task<HttpResponseMessage> SwapAsync(int first, int second) =>
            musician.PostAsync("/api/bands/rotation/swap", new { date = Week(first), otherDate = Week(second) });

        async Task WriteAsync(string? text) => Assert.Equal(
            HttpStatusCode.OK,
            (await musician.PutAsync("/api/schedule/cells", new { date = Week(2), columnId = column.Id, personIds = Array.Empty<Guid>(), text })).StatusCode);

        // Poslední písmeno kapely v šesti nedělích od té před začátkem; pomlčka = prázdno.
        async Task<string> RotaAsync()
        {
            var rota = await musician.GetJsonAsync<ScheduleDto>($"/api/schedule?from={Week(-1):yyyy-MM-dd}&to={Week(4):yyyy-MM-dd}");
            var id = rota.Columns.Single(c => c.Name is "Vedoucí kapely" or "Worship leader").Id;
            return string.Concat(rota.Days.Select(d => d.Cells.FirstOrDefault(c => c.ColumnId == id)?.Text?[^1] ?? '-'));
        }
    }

    [Fact]
    public async Task Rota_columns_say_whom_to_offer()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var columns = (await admin.GetJsonAsync<ScheduleDto>("/api/schedule")).Columns;
        var codes = (await admin.GetJsonAsync<List<ChRM.Application.ServiceTypes.ServiceTypeDto>>("/api/service-types")).ToDictionary(s => s.Id, s => s.Code);
        string Of(params string[] names)
        {
            var column = columns.Single(c => names.Contains(c.Name));
            return string.Join('+', new[] { column.ServiceTypeId, column.SecondServiceTypeId }.OfType<Guid>().Select(id => codes[id])) + (column.AllowOthers ? "+kdokoli" : "");
        }

        Assert.Equal("starsi+vikar+kdokoli", Of("Kázání", "Sermon"));
        Assert.Equal("vedouci-kapely", Of("Vedoucí kapely", "Worship leader"));
        Assert.Equal("hudebnik", Of("Vyznavač", "Confession"));
        Assert.Equal("hlidac+chuva", columns.Where(c => c.SecondServiceTypeId is not null && !c.AllowOthers).Select(c => Of(c.Name)).Single());
    }

    [Fact]
    public async Task Songs_are_picked_right_in_the_rota_cell()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        using var leader = await factory.LoginAsAsync("vedouci@chrm.local");
        var ids = new List<Guid>();
        foreach (var name in new[] { "Buňka A", "Buňka B", "Buňka C", "Buňka D" })
        {
            ids.Add((await admin.PostJsonAsync<SongId>("/api/songs", new { name })).Id);
        }

        const string url = "/api/schedule?from=2032-03-07&to=2032-03-07";
        var slots = (await leader.GetJsonAsync<ScheduleDto>(url)).Columns.Where(c => c.SongSlot is not null).OrderBy(c => c.SongSlot).Select(c => c.Id).ToArray();
        Assert.Contains(await leader.GetJsonAsync<List<ScheduleSongDto>>("/api/schedule/songs"), s => s.Name == "Buňka A");

        // Druhá píseň může být vybraná dřív než první a nesmí na její místo přeskočit.
        Assert.Equal(HttpStatusCode.OK, (await PickAsync(1, ids[1])).StatusCode);
        Assert.Equal("|Buňka B|", await RotaAsync());
        Assert.Equal(HttpStatusCode.OK, (await PickAsync(2, ids[3], ids[2])).StatusCode);
        Assert.Equal("|Buňka B|Buňka D, Buňka C", await RotaAsync());

        // Plán napsaný jako text se zapíše spolu s ostatními.
        Assert.Equal(HttpStatusCode.OK, (await PickAsync(1)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PickAsync(2)).StatusCode);
        await leader.PutAsync("/api/schedule/cells", new { date = "2032-03-07", columnId = slots[0], personIds = Array.Empty<Guid>(), text = "bunka a" });
        Assert.Equal(HttpStatusCode.OK, (await PickAsync(2, ids[2], ids[3])).StatusCode);
        Assert.Equal("Buňka A||Buňka C, Buňka D", await RotaAsync());
        var song = (await admin.GetJsonAsync<List<Application.Songs.SongListItemDto>>("/api/songs")).Single(s => s.Id == ids[3]);
        Assert.Equal([4], song.PlayPositions);

        Assert.Equal(HttpStatusCode.BadRequest, (await PickAsync(0, ids[0], ids[1])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PickAsync(1, ids[0])).StatusCode);
        Assert.Equal("Buňka A||Buňka C, Buňka D", await RotaAsync());

        Task<HttpResponseMessage> PickAsync(int slot, params Guid[] songIds) =>
            leader.PutAsync("/api/schedule/songs", new { date = "2032-03-07", columnId = slots[slot], songIds });

        async Task<string> RotaAsync()
        {
            var day = Assert.Single((await leader.GetJsonAsync<ScheduleDto>(url)).Days);
            return string.Join('|', slots.Select(id => day.Cells.SingleOrDefault(c => c.ColumnId == id)?.Text));
        }
    }

    [Fact]
    public async Task Repeated_import_moves_only_what_changed_in_the_sheet()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var (personId, _) = await factory.CreateUserAsync("Vendelin", "Clen");
        foreach (var name in new[] { "Týdenní A", "Týdenní, s čárkou", "Týdenní C" })
        {
            await admin.PostJsonAsync<SongId>("/api/songs", new { name });
        }

        const string range = "/api/schedule?from=2024-03-03&to=2024-03-03";
        var columns = (await admin.GetJsonAsync<ScheduleDto>(range)).Columns;
        var peopleColumns = columns.Where(c => c.Kind == Domain.Schedule.ScheduleColumnKind.People).Take(2).ToArray();
        var songColumns = columns.Where(c => c.Kind == Domain.Schedule.ScheduleColumnKind.Text).Take(3).ToArray();
        var header = $"Datum\t{string.Join('\t', peopleColumns.Concat(songColumns).Select(c => c.Name))}\tNový sloupec";

        // Neznámá přezdívka zůstane jako text a písně proběhlé neděle se zapíšou do Písní.
        var first = await ImportAsync("Venda\tVenda (Jan 3)\tTydenni A\tTýdenní C\tTýdenní, s čárkou\tnavíc");
        Assert.Equal((2, 0, 1), (first.FilledCells, first.Changes.Count, first.SongDays));
        Assert.Contains("Venda", first.UnknownNames);
        Assert.True(Assert.Single(first.Columns, c => c.IsNew).IsSkipped);
        var day = await DayAsync();
        Assert.Equal("Venda", Cell(day, peopleColumns[0].Id).Text);
        Assert.Equal(["Týdenní A", "Týdenní C", "Týdenní, s čárkou"], songColumns.Select(c => Cell(day, c.Id).Text));

        // Přiřazená přezdívka se doplní, i když se sheet nezměnil.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync("/api/schedule/import/alias", new { name = "Venda", personId })).StatusCode);
        var second = await ImportAsync("Venda\tVenda (Jan 3)\tTydenni A\tTýdenní C\tTýdenní, s čárkou\tnavíc");
        Assert.Equal((0, 0, 0, 2), (second.FilledCells, second.Changes.Count, second.SongDays, second.UnchangedCells));
        var linked = Cell(await DayAsync(), peopleColumns[0].Id);
        Assert.Null(linked.Text);
        Assert.Equal((personId, "Venda"), (Assert.Single(linked.People).Id, linked.People[0].Nickname));

        // Ruční úprava v appce vydrží, dokud se buňka nezmění i v sheetu.
        await admin.PutAsync("/api/schedule/cells", new { date = "2024-03-03", columnId = peopleColumns[0].Id, personIds = Array.Empty<Guid>(), text = "Ručně" });
        var third = await ImportAsync("Venda\t\tTýdenní C\tTýdenní A\t\t");
        Assert.Equal("Ručně", Cell(await DayAsync(), peopleColumns[0].Id).Text);

        // V sheetu smazaná buňka zmizí i tady; zapsané písně se nemění, jen se upozorní na rozdíl.
        Assert.Equal((peopleColumns[1].Name, null), (Assert.Single(third.Changes).Column, third.Changes[0].New));
        Assert.DoesNotContain((await DayAsync()).Cells, c => c.ColumnId == peopleColumns[1].Id);
        Assert.Single(third.Warnings);
        Assert.Equal("Týdenní A", Cell(await DayAsync(), songColumns[0].Id).Text);

        async Task<ScheduleImportResultDto> ImportAsync(string row) => await admin.PostJsonAsync<ScheduleImportResultDto>(
            "/api/schedule/import/paste", new { text = $"{header}\n2024-03-03\t{row}\n", createMissingPeople = false, skipNewColumns = true });

        async Task<ScheduleDayDto> DayAsync() => Assert.Single((await admin.GetJsonAsync<ScheduleDto>(range)).Days);

        static ScheduleCellDto Cell(ScheduleDayDto day, Guid columnId) => day.Cells.Single(c => c.ColumnId == columnId);
    }

    [Fact]
    public async Task Admin_adds_exactly_one_week_from_the_sheet_and_other_weeks_stay()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        const string range = "/api/schedule?from=2033-03-06&to=2033-03-13";
        var columns = (await admin.GetJsonAsync<ScheduleDto>(range)).Columns
            .Where(c => c is { SongSlot: null, Kind: Domain.Schedule.ScheduleColumnKind.People }).Take(3).ToList();
        var header = $"Datum\t{string.Join('\t', columns.Select(c => c.Name))}";
        await WriteAsync("2033-03-06", "Ručně");
        await WriteAsync("2033-03-13", "Další týden");

        // Náhled nic neuloží a řekne, co se stane s každou buňkou.
        var preview = await WeekAsync("6.3.2033\tZe sheetu 1\tZe sheetu 2\t", commit: false);
        Assert.Equal([ScheduleWeekCellState.Kept, ScheduleWeekCellState.New], preview.WeekCells.Select(c => c.State));
        Assert.Equal(("Ručně", "Ze sheetu 1"), (preview.WeekCells[0].Current, preview.WeekCells[0].Sheet));
        Assert.Equal("Ručně|", await TextsAsync("2033-03-06"));

        await WeekAsync("6.3.2033\tZe sheetu 1\tZe sheetu 2\t", commit: true);
        Assert.Equal("Ručně|Ze sheetu 2", await TextsAsync("2033-03-06"));
        await WeekAsync("6.3.2033\tZe sheetu 1\tZe sheetu 2\t", commit: true, overwrite: true);
        Assert.Equal("Ze sheetu 1|Ze sheetu 2", await TextsAsync("2033-03-06"));
        Assert.Equal("Další týden|", await TextsAsync("2033-03-13"));

        // Víc týdnů najednou, chybějící nadpisy ani jiná role neprojdou.
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(admin, header, "6.3.2033\tX\tX\n13.3.2033\tX\tX")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(admin, null, "13.3.2033\tX\tX")).StatusCode);
        using var elder = await factory.LoginAsAsync("vedouci@chrm.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(elder, header, "13.3.2033\tX\tX")).StatusCode);
        Assert.Equal("Další týden|", await TextsAsync("2033-03-13"));

        async Task<ScheduleImportResultDto> WeekAsync(string row, bool commit, bool overwrite = false) =>
            await admin.PostJsonAsync<ScheduleImportResultDto>("/api/schedule/import/week", new { header, row, overwrite, commit });

        static Task<HttpResponseMessage> PostAsync(ApiClient client, string? header, string row) =>
            client.PostAsync("/api/schedule/import/week", new { header, row, overwrite = true, commit = true });

        Task WriteAsync(string date, string text) =>
            admin.PutAsync("/api/schedule/cells", new { date, columnId = columns[0].Id, personIds = Array.Empty<Guid>(), text });

        async Task<string> TextsAsync(string date)
        {
            var day = (await admin.GetJsonAsync<ScheduleDto>(range)).Days.Single(d => d.Date == DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture));
            return string.Join('|', columns.Take(2).Select(c => day.Cells.SingleOrDefault(x => x.ColumnId == c.Id)?.Text));
        }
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
