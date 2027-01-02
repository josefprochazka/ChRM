using ChRM.Application.RoleRequests;
using ChRM.Application.ServiceTypes;
using ChRM.Application.People;
using ChRM.Application.Admin;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using ChRM.Application.Songs;
using ChRM.Domain.Services;
using ChRM.Domain.Access;
using ChRM.Infrastructure.Persistence;
using ChRM.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ChRM.IntegrationTests.Api;

/// <summary>Písně, role Hudebník a nastavování práv rolím.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class SongsAndRolesTests(ChrmApiFactory factory)
{
    [Fact]
    public async Task Musician_reads_and_edits_songs_but_cannot_manage_bands_or_see_people()
    {
        var (_, email) = await factory.CreateUserAsync("Misa", Roles.Musician);
        using var musician = await factory.LoginAsAsync(email);

        Assert.Equal(HttpStatusCode.OK, (await musician.GetAsync("/api/songs")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await musician.GetAsync("/api/bands")).StatusCode);
        var created = await musician.PostJsonAsync<IdResponse>("/api/songs", new { name = "Píseň od hudebníka", key = "Em", lyrics = "[Em]Ahoj [Fis]světe\r\n[2x]" });
        var song = await musician.GetJsonAsync<SongDetailDto>($"/api/songs/{created.Id}");
        Assert.Equal("Emi", song.Key);
        Assert.Equal("[Emi]Ahoj [F#]světe\n[2x]", song.Lyrics);
        Assert.Equal(HttpStatusCode.Forbidden, (await musician.PostAsync("/api/bands", new { name = "Kapela" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await musician.GetAsync("/api/people")).StatusCode);
    }

    [Fact]
    public async Task Banned_song_is_marked_only_for_musicians_elders_and_admin()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var song = await admin.PostJsonAsync<IdResponse>("/api/songs", new { name = "Píseň, co se nehraje" });
        var url = $"/api/songs/{song.Id}";
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"{url}/banned", new { banned = true })).StatusCode);

        foreach (var (role, sees) in new[] { (Roles.Musician, true), (Roles.Elder, true), (Roles.Vicar, true), (Roles.Member, false) })
        {
            var (_, email) = await factory.CreateUserAsync("Zakaz" + role, role);
            using var person = await factory.LoginAsAsync(email);
            Assert.Equal(sees, (await person.GetJsonAsync<SongDetailDto>(url)).IsBanned);
            Assert.Equal(sees, (await person.GetJsonAsync<List<SongListItemDto>>("/api/songs")).Single(s => s.Id == song.Id).IsBanned);
            Assert.Equal(sees ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden, (await person.PutAsync($"{url}/banned", new { banned = true })).StatusCode);
        }

        // V „Co kdo smí“ to jde roli vzít i dát.
        const string permissions = "/api/admin/roles/Vikar/permissions";
        var (_, vicarEmail) = await factory.CreateUserAsync("ZakazBezPrava", Roles.Vicar);
        using var vicar = await factory.LoginAsAsync(vicarEmail);
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsync(permissions, new { permissions = List("songs.read") })).StatusCode);
            Assert.False((await vicar.GetJsonAsync<SongDetailDto>(url)).IsBanned);
        }
        finally
        {
            await admin.PutAsync(permissions, new { permissions = (string[]?)null });
        }

        Assert.True((await vicar.GetJsonAsync<SongDetailDto>(url)).IsBanned);
    }

    [Fact]
    public async Task Plain_member_reads_songs_but_cannot_edit_them()
    {
        var (_, email) = await factory.CreateUserAsync("Petr", Roles.Member);
        using var member = await factory.LoginAsAsync(email);

        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("/api/songs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsync("/api/songs", new { name = "Nesmím" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostFilesAsync("/api/songs/import/chordpro", "files", ("a.cho", "{title: A}\n[C]a"u8.ToArray()))).StatusCode);
    }

    [Fact]
    public async Task Admin_changes_what_a_role_may_do_and_it_applies_at_once()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var (_, email) = await factory.CreateUserAsync("Nova", Roles.NonMember);
        using var newcomer = await factory.LoginAsAsync(email);
        const string url = "/api/admin/roles/Neclen/permissions";
        Assert.Equal(HttpStatusCode.Forbidden, (await newcomer.GetAsync("/api/songs")).StatusCode);

        try
        {
            // Úpravy písní si přiberou i čtení; co není vybrané, role nemá.
            Assert.Equal(HttpStatusCode.OK, (await SetAsync(admin, "songs.edit")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await newcomer.GetAsync("/api/songs")).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await newcomer.PostAsync("/api/songs", new { name = "Píseň od nováčka" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await newcomer.GetAsync("/api/schedule")).StatusCode);

            // Správu přístupů nejde dát nikomu dalšímu, práva správce měnit a nikdo jiný práva nenastaví.
            Assert.Equal(HttpStatusCode.BadRequest, (await SetAsync(admin, "access.manage")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/admin/roles/Admin/permissions", new { permissions = Array.Empty<string>() })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SetAsync(newcomer, "songs.edit")).StatusCode);
        }
        finally
        {
            await admin.PutAsync(url, new { permissions = (string[]?)null });
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await newcomer.GetAsync("/api/songs")).StatusCode);

        static Task<HttpResponseMessage> SetAsync(ApiClient client, string permission) => client.PutAsync(url, new { permissions = new[] { permission } });
    }

    [Fact]
    public async Task ChordPro_import_fills_missing_lyrics_creates_new_songs_and_never_overwrites()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var existing = await admin.PostJsonAsync<IdResponse>("/api/songs", new { name = "Hle náš import", author = "Autor z appky" });
        (string, byte[])[] files =
        [
            ("hle.cho", Encoding.UTF8.GetBytes("{title: Hle, Náš Import}\n{artist: Někdo jiný}\n{key: G}\n{c: V1}\n[G]Hle [Bm]náš")),
            ("nova.cho", Encoding.UTF8.GetBytes("{title: Úplně nová z importu}\n{subtitle: Brand new}\n{key: C}\n[C]A [B]b [F]c")),
            ("bez-nazvu.cho", Encoding.UTF8.GetBytes("[C]text")),
        ];

        var first = await admin.PostFilesAsync("/api/songs/import/chordpro", "files", files);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var result = (await first.Content.ReadFromJsonAsync<ChordProImportResultDto>(ApiClient.Json))!;
        Assert.Equal((1, 1), (result.Created, result.Filled));
        Assert.Equal(["bez-nazvu.cho"], result.Unreadable);

        var song = await admin.GetJsonAsync<SongDetailDto>($"/api/songs/{existing.Id}");
        Assert.Equal("Hle náš import", song.Name);
        Assert.Equal("Autor z appky", song.Author);
        Assert.Equal("{c: Sloka 1}\n[G]Hle [Hmi]náš", song.Lyrics);

        var again = (await (await admin.PostFilesAsync("/api/songs/import/chordpro", "files", files))
            .Content.ReadFromJsonAsync<ChordProImportResultDto>(ApiClient.Json))!;
        Assert.Equal((0, 0), (again.Created, again.Filled));
        Assert.Equal(2, again.AlreadyHadLyrics.Count);
    }

    [Fact]
    public async Task Admin_may_grant_anything_but_the_list_of_permissions_stays_with_the_admin()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var (_, email) = await factory.CreateUserAsync("Povereny", Roles.NonMember);
        using var person = await factory.LoginAsAsync(email);
        const string url = "/api/admin/roles/Neclen/permissions";
        var overview = await admin.GetJsonAsync<PermissionOverviewDto>("/api/admin/permissions");
        Assert.DoesNotContain(overview.Permissions, p => p.Key == "access.manage");
        Assert.DoesNotContain(overview.Roles, r => r.Role == Roles.Admin);

        try
        {
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsync(url, new { permissions = overview.Permissions.Where(p => p.OnlyRoles is null).Select(p => p.Key) })).StatusCode);

            foreach (var allowed in new[] { "/api/admin/audit", "/api/people?hasAccess=true", "/api/service-types", "/api/church", "/api/groups" })
            {
                Assert.Equal(HttpStatusCode.OK, (await person.GetAsync(allowed)).StatusCode);
            }

            foreach (var forbidden in new[] { "/api/admin/permissions", "/api/admin/users", "/api/church/join-requests", "/api/elders/notes" })
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync(forbidden)).StatusCode);
            }

            Assert.Equal(HttpStatusCode.Forbidden, (await person.PutAsync(url, new { permissions = (string[]?)null })).StatusCode);
        }
        finally
        {
            await admin.PutAsync(url, new { permissions = (string[]?)null });
        }
    }

    [Fact]
    public async Task Invitation_gives_the_chosen_roles_in_one_step()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var email = $"pozvany-{Guid.NewGuid():N}@example.com";
        var person = await admin.PostJsonAsync<PersonDetailDto>("/api/people", new { firstName = "Pozvaný", email, membershipStatus = "Member" });
        var url = $"/api/admin/users/{person.Id}/access";

        // Neznámá role: nic se neuloží a nic neodejde.
        string[] unknown = ["neznama-role"];
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync(url, new { roles = unknown })).StatusCode);
        Assert.False((await admin.GetJsonAsync<PersonDetailDto>($"/api/people/{person.Id}")).HasAccess);

        var result = await admin.PostJsonAsync<GrantAccessResultDto>(url, new { roles = new[] { Roles.Member, Roles.Musician } });
        Assert.True(result.InvitationSent);
        Assert.Single(factory.Emails.Sent, m => m.To == email);
        var user = (await admin.GetJsonAsync<List<AdminUserDto>>("/api/admin/users")).Single(u => u.PersonId == person.Id);
        Assert.True(user.HasAccess);
        Assert.Contains(Roles.Member, user.Roles);
        Assert.Contains(Roles.Musician, user.Roles);
        Assert.DoesNotContain(Roles.Admin, user.Roles);
    }

    [Fact]
    public async Task Invitation_can_make_a_servant_with_or_without_a_service()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        string[] greeting = ["vitac"], unknown = ["neznama"];

        // S vybranou službou.
        var greeter = await InviteAsync(new { roles = new[] { Roles.Member }, services = greeting });
        Assert.Equal([Roles.Member, Roles.Serving], greeter.Roles);
        Assert.Equal("vitac", Assert.Single(greeter.Services).Code);

        // Bez služby: Služebník zůstane i sám o sobě a dá se zase odebrat.
        var servant = await InviteAsync(new { roles = new[] { Roles.Serving }, services = Array.Empty<string>() });
        Assert.Equal([Roles.Serving], servant.Roles);
        Assert.Empty(servant.Services);
        await admin.PutAsync($"/api/admin/users/{servant.PersonId}/roles", new { roles = Array.Empty<string>() });
        Assert.Equal([Roles.NonMember], (await UserAsync(servant.PersonId)).Roles);

        async Task<AdminUserDto> InviteAsync(object request)
        {
            var person = await admin.PostJsonAsync<PersonDetailDto>(
                "/api/people", new { firstName = "Služebník", email = $"sluzebnik-{Guid.NewGuid():N}@example.com", membershipStatus = "Member" });
            var url = $"/api/admin/users/{person.Id}/access";
            Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync(url, new { roles = Array.Empty<string>(), services = unknown })).StatusCode);
            await admin.PostJsonAsync<GrantAccessResultDto>(url, request);
            return await UserAsync(person.Id);
        }

        async Task<AdminUserDto> UserAsync(Guid id) =>
            (await admin.GetJsonAsync<List<AdminUserDto>>("/api/admin/users")).Single(u => u.PersonId == id);
    }

    [Fact]
    public async Task Songs_analyzer_backup_imports_once_and_matches_names_without_diacritics()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var backup = """
            {
              "createdAt": "2026-12-15T23:01:00.000Z",
              "songs": [ { "id": 1, "name": "Import píseň A" }, { "id": 2, "name": "MILOST ÚŽASNÁ" } ],
              "history": [
                { "id": 10, "date": "2023-09-16T22:00:00.000Z", "songId": 1 },
                { "id": 11, "date": "2023-09-16T22:00:00.000Z", "songId": 2 },
                { "id": 12, "date": "2023-09-23T22:00:00.000Z", "songId": 99 }
              ]
            }
            """;
        var bytes = Encoding.UTF8.GetBytes(backup);

        var first = await admin.PostFileAsync("/api/songs/import/songs-analyzer", "songs-backup.json", bytes);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var result = (await first.Content.ReadFromJsonAsync<SongImportResultDto>(ApiClient.Json))!;
        Assert.Equal(1, result.SongsCreated); // „Milost úžasná“ už je v ukázkových datech
        Assert.Equal(1, result.SongsMatched);
        Assert.Equal(2, result.PlaysAdded);
        Assert.Equal(1, result.UnknownReferences);

        var again = (await (await admin.PostFileAsync("/api/songs/import/songs-analyzer", "songs-backup.json", bytes))
            .Content.ReadFromJsonAsync<SongImportResultDto>(ApiClient.Json))!;
        Assert.Equal(0, again.SongsCreated);
        Assert.Equal(0, again.PlaysAdded);
        Assert.Equal(2, again.PlaysSkipped);

        var songs = await admin.GetJsonAsync<List<SongListItemDto>>("/api/songs");
        var imported = Assert.Single(songs, s => s.Name == "Import píseň A");
        Assert.Equal([new DateOnly(2023, 9, 17)], imported.PlayedOn);
    }

    [Fact]
    public async Task Order_of_songs_in_a_day_is_kept_and_can_be_changed()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var ids = new List<Guid>();
        foreach (var name in new[] { "Pořadí C", "Pořadí A", "Pořadí B" })
        {
            ids.Add((await admin.PostJsonAsync<IdResponse>("/api/songs", new { name })).Id);
        }

        await SetAsync(ids[0], ids[1], ids[2]);
        Assert.Equal("1,2,3", await PositionsAsync());

        // Prostřední píseň pryč, zbylé v opačném pořadí.
        await SetAsync(ids[2], ids[0]);
        Assert.Equal("2,0,1", await PositionsAsync());

        async Task SetAsync(params Guid[] songIds) => Assert.Equal(
            HttpStatusCode.NoContent,
            (await admin.PutAsync("/api/songs/plays", new { date = "2022-05-01", songIds })).StatusCode);

        async Task<string> PositionsAsync()
        {
            var songs = await admin.GetJsonAsync<List<SongListItemDto>>("/api/songs");
            return string.Join(',', ids.Select(id => songs.Single(s => s.Id == id).PlayPositions.SingleOrDefault()));
        }
    }

    [Fact]
    public async Task Songs_analyzer_import_orders_by_id_and_fills_only_unknown_positions()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var bytes = Encoding.UTF8.GetBytes("""
            {
              "songs": [ { "id": 1, "name": "Pozice první" }, { "id": 2, "name": "Pozice druhá" } ],
              "history": [
                { "id": 21, "date": "2022-06-11T22:00:00.000Z", "songId": 2 },
                { "id": 20, "date": "2022-06-11T22:00:00.000Z", "songId": 1 }
              ]
            }
            """);
        await ImportAsync();
        Assert.Equal("1,2", await PositionsAsync());

        // Zápisy z dřívějšího importu pořadí neměly – opakovaný import ho doplní.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChrmDbContext>();
            await db.SongPlays.IgnoreQueryFilters().Where(p => p.PlayedOn == new DateOnly(2022, 6, 12))
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.Position, 0));
        }

        Assert.Equal("0,0", await PositionsAsync());
        await ImportAsync();
        Assert.Equal("1,2", await PositionsAsync());

        // Pořadí změněné v appce už import nepřepíše.
        var songs = await admin.GetJsonAsync<List<SongListItemDto>>("/api/songs");
        Guid[] songIds = [songs.Single(s => s.Name == "Pozice druhá").Id, songs.Single(s => s.Name == "Pozice první").Id];
        await admin.PutAsync("/api/songs/plays", new { date = "2022-06-12", songIds });
        await ImportAsync();
        Assert.Equal("2,1", await PositionsAsync());

        async Task ImportAsync() => Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostFileAsync("/api/songs/import/songs-analyzer", "b.json", bytes)).StatusCode);

        async Task<string> PositionsAsync()
        {
            var list = await admin.GetJsonAsync<List<SongListItemDto>>("/api/songs");
            return $"{list.Single(s => s.Name == "Pozice první").PlayPositions.Single()},{list.Single(s => s.Name == "Pozice druhá").PlayPositions.Single()}";
        }
    }

    [Fact]
    public async Task Duplicate_song_name_is_rejected()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        var response = await admin.PostAsync("/api/songs", new { name = "jak VELKY jsi" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Who_is_who_lists_people_and_adding_an_elder_gives_the_role()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        using var member = await factory.LoginAsAsync("clen@chrm.local");
        var (personId, email) = await factory.CreateUserAsync("Pavla");
        using var person = await factory.LoginAsAsync(email);
        // „Role a štítky“ vidí až ten, kdo slouží.
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/service-types/teams")).StatusCode);
        var teams = await admin.GetJsonAsync<List<TeamDto>>("/api/service-types/teams");
        Assert.Equal("starsi", teams.First(t => t.Kind == ServiceKind.Leadership).Code);

        // Vedoucí skupinky je štítek jako každý jiný – udělá z člověka služebníka, staršovstvo neuvidí.
        Assert.Equal(HttpStatusCode.OK, (await AddAsync("vedouci-skupinky")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/service-types/teams")).StatusCode);
        Assert.Contains(await TeamAsync(admin, "vedouci-skupinky"), p => p.Id == personId);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/elders/notes")).StatusCode);

        // Starší je role – přidáním do seznamu ji člověk hned má, odebráním ztratí.
        Assert.Equal(HttpStatusCode.OK, (await AddAsync("starsi")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/elders/notes")).StatusCode);
        var user = (await admin.GetJsonAsync<List<AdminUserDto>>("/api/admin/users")).Single(u => u.PersonId == personId);
        Assert.Equal([Roles.Member, Roles.Serving, Roles.Elder], user.Roles);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/admin/users/{personId}/roles", new { roles = new[] { Roles.Member } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/elders/notes")).StatusCode);
        Assert.DoesNotContain(await TeamAsync(admin, "starsi"), p => p.Id == personId);

        // Vikář je další samostatná role.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/admin/users/{personId}/roles", new { roles = new[] { Roles.Vicar } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/elders/notes")).StatusCode);
        Assert.Contains(await TeamAsync(admin, "vikar"), p => p.Id == personId);

        // Štítek přijde s rolí a běžný člen ho v Lidech vidí; Kazatel už mezi štítky není.
        var listed = await member.GetJsonAsync<ChRM.Application.Common.PagedResult<PersonListItemDto>>("/api/people?search=Pavla&pageSize=100");
        Assert.Equal(["vedouci-skupinky", "vikar"], listed.Items.Single(p => p.Id == personId).Services.Select(s => s.Code).Order());
        Assert.DoesNotContain(teams, t => t.Code == "kazatel");
        Assert.DoesNotContain(await TeamAsync(admin, "starsi"), p => p.Id == personId);

        Task<HttpResponseMessage> AddAsync(string code) =>
            admin.PostAsync($"/api/people/{personId}/services", new { serviceTypeId = teams.Single(t => t.Code == code).Id });
    }

    [Fact]
    public async Task Admin_adds_own_role_gives_it_permissions_and_people()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var (personId, email) = await factory.CreateUserAsync("Rezie", Roles.NonMember);
        using var person = await factory.LoginAsAsync(email);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.PostAsync("/api/service-types", new { code = "role-moje", name = "Moje", kind = "Role", color = "teal" })).StatusCode);

        var role = await admin.PostJsonAsync<ServiceTypeDto>("/api/service-types", new { code = "role-rezie", name = "Režie", kind = "Role", color = "teal" });
        var overview = await (await admin.PutAsync("/api/admin/roles/role-rezie/permissions", new { permissions = List("schedule.edit") })).Content.ReadAsStringAsync();
        Assert.Contains("role-rezie", overview, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/schedule")).StatusCode);

        // Přidělením role práva získá, vypnutím role o ně přijde.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/admin/users/{personId}/roles", new { roles = List("role-rezie") })).StatusCode);
        Assert.True((await person.GetJsonAsync<Application.Schedule.ScheduleDto>("/api/schedule")).CanEdit);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsync($"/api/service-types/{role.Id}", new { name = "Režie", isActive = false, color = "teal" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/schedule")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsync($"/api/admin/users/{personId}/roles", new { roles = List("role-neni") })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/admin/roles/role-neni/permissions", new { permissions = List("songs.read") })).StatusCode);
    }

    [Fact]
    public async Task People_ask_for_roles_and_admin_approves_them_in_bulk()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var (personId, email) = await factory.CreateUserAsync("Zadatel", Roles.NonMember);
        using var person = await factory.LoginAsAsync(email);

        // Nabízí se všechno, co jde přidělit – i Starší a Správce. Automatické role (Nečlen, Služebník) ne.
        var options = await person.GetJsonAsync<List<RoleOptionDto>>("/api/role-requests/my");
        Assert.Contains(options, o => o.Code == "starsi");
        Assert.Contains(options, o => o.Code == "Admin");
        Assert.DoesNotContain(options, o => o.Code is "Neclen" or "Sluzba");
        Assert.Equal(HttpStatusCode.NotFound, (await person.PostAsync("/api/role-requests/my", new { codes = List("neexistuje") })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/role-requests")).StatusCode);

        // Žádost sama nic nedává, dvojí odeslání nevadí a jde vzít zpět.
        string[] codes = ["Clen", "hudebnik", "technika", "vitac", "starsi", "Admin"];
        Assert.Equal(HttpStatusCode.OK, (await person.PostAsync("/api/role-requests/my", new { codes })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await person.PostAsync("/api/role-requests/my", new { codes })).StatusCode);
        // Správce dostane jeden e-mail s odkazem na žádosti (druhé odeslání už nic nového nepřineslo), žadatel ani běžný člen ne.
        var mail = Assert.Single(factory.Emails.Sent, m => m.To == "admin@chrm.local" && m.Subject.Contains("Zadatel", StringComparison.Ordinal));
        Assert.Contains("/church/requests", mail.TextBody, StringComparison.Ordinal);
        Assert.Contains("Starší", mail.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain(factory.Emails.Sent, m => m.To == email || (m.To == "clen@chrm.local" && m.Subject.Contains("Zadatel", StringComparison.Ordinal)));

        Assert.Equal(HttpStatusCode.OK, (await person.DeleteAsync("/api/role-requests/my/vitac")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/songs")).StatusCode);
        var pending = (await admin.GetJsonAsync<List<RoleRequestDto>>("/api/role-requests")).Where(r => r.PersonId == personId).ToList();
        Assert.Equal(5, pending.Count);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/elders/notes")).StatusCode);

        Guid[] sound = [pending.Single(r => r.Code == "technika").Id];
        Assert.Equal(HttpStatusCode.Forbidden, (await person.PostAsync("/api/role-requests/decide", new { ids = sound, approve = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync("/api/role-requests/decide", new { ids = sound, approve = false })).StatusCode);
        var all = pending.Select(r => r.Id).ToList();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync("/api/role-requests/decide", new { ids = all, approve = true })).StatusCode);

        // Žadatel dostane jeden e-mail za každé rozhodnutí; už zamítnutá žádost se do schválení nepočítá.
        var answers = factory.Emails.Sent.Where(m => m.To == email).ToList();
        Assert.Equal(2, answers.Count);
        var rejected = Assert.Single(answers, m => m.TextBody.Contains("/ask", StringComparison.Ordinal));
        var approved = Assert.Single(answers, m => m.TextBody.Contains("/church", StringComparison.Ordinal));
        var soundName = options.Single(o => o.Code == "technika").Name;
        Assert.Contains(soundName, rejected.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain(soundName, approved.TextBody, StringComparison.Ordinal);
        Assert.Contains("Starší", approved.TextBody, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/songs")).StatusCode);
        var after = (await person.GetJsonAsync<List<RoleOptionDto>>("/api/role-requests/my")).ToDictionary(o => o.Code, o => o.State);
        Assert.Equal((RoleOptionState.Owned, RoleOptionState.Owned, RoleOptionState.Free), (after["Clen"], after["hudebnik"], after["technika"]));

        Assert.Equal((RoleOptionState.Owned, RoleOptionState.Owned), (after["starsi"], after["Admin"]));

        // V „Kdo je kdo“ je mezi členy i služebníky.
        Assert.Contains(await TeamAsync(admin, "Clen"), p => p.Id == personId);
        Assert.Contains(await TeamAsync(admin, "Sluzba"), p => p.Id == personId);
        Assert.DoesNotContain(await TeamAsync(admin, "Neclen"), p => p.Id == personId);
    }

    private static string[] List(string item) => [item];

    private static async Task<IReadOnlyList<PersonRefDto>> TeamAsync(ApiClient client, string code) =>
        (await client.GetJsonAsync<List<TeamDto>>("/api/service-types/teams")).Single(t => t.Code == code).People;

    [Fact]
    public async Task Band_leader_gets_a_label_and_musician_may_record_songs()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var (personId, email) = await factory.CreateUserAsync("Ondra", Roles.Musician);
        var band = await admin.PostJsonAsync<IdResponse>("/api/bands", new { name = "Testovací kapela" });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/bands/{band.Id}/members/{personId}", new { instrument = "kytara", isLeader = true })).StatusCode);
        Assert.Contains(await TeamAsync(admin, "vedouci-kapely"), p => p.Id == personId);

        using var leader = await factory.LoginAsAsync(email);
        var songs = await leader.GetJsonAsync<List<SongListItemDto>>("/api/songs");

        var response = await leader.PutAsync("/api/songs/plays", new { date = "2026-12-20", songIds = new[] { songs[0].Id } });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Band_leader_role_creates_bands_and_is_always_a_musician()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var (personId, email) = await factory.CreateUserAsync("Kapelnice");
        var (otherId, _) = await factory.CreateUserAsync("Basista");
        using var leader = await factory.LoginAsAsync(email);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PostAsync("/api/bands", new { name = "Nejde" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/admin/users/{personId}/roles", new { roles = new[] { Roles.Member, Roles.BandLeader } })).StatusCode);
        var user = (await admin.GetJsonAsync<List<AdminUserDto>>("/api/admin/users")).Single(u => u.PersonId == personId);
        Assert.Equal([Roles.Member, Roles.Musician, Roles.BandLeader, Roles.Serving], user.Roles);

        var band = await leader.PostJsonAsync<IdResponse>("/api/bands", new { name = "Kapela od vedoucí" });
        Assert.Equal(HttpStatusCode.NoContent, (await leader.PutAsync($"/api/bands/{band.Id}/members/{personId}", new { instrument = "zpěv", isLeader = true })).StatusCode);

        // Korunka od vedoucího kapely nedává roli, tu smí přidělit jen správce.
        Assert.Equal(HttpStatusCode.NoContent, (await leader.PutAsync($"/api/bands/{band.Id}/members/{otherId}", new { instrument = "basa", isLeader = true })).StatusCode);
        Assert.DoesNotContain(await TeamAsync(admin, "vedouci-kapely"), p => p.Id == otherId);

        // Dokud je vedoucí kapely, Hudebník mu odebrat nejde.
        var musician = (await admin.GetJsonAsync<List<TeamDto>>("/api/service-types/teams")).Single(t => t.Code == "hudebnik");
        Assert.Contains(musician.People, p => p.Id == personId);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"/api/people/{personId}/services/{musician.Id}")).StatusCode);
    }

    private sealed record IdResponse(Guid Id);
}
