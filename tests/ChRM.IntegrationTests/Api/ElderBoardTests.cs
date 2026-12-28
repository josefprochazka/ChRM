using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using ChRM.Application.Authorization;
using ChRM.Application.Elders;
using ChRM.Domain.Access;
using ChRM.Domain.Elders;
using ChRM.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ChRM.IntegrationTests.Api;

/// <summary>Staršovstvo: agenda, lidé, úkoly. Hlavně to, že se k nim nedostane nikdo jiný.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class ElderBoardTests(ChrmApiFactory factory)
{
    private static readonly string[] ReadUrls =
        ["people", "agenda", "cases", "tasks", "tasks/mine", "notes"];

    private sealed record IdDto(Guid Id);

    [Theory]
    [InlineData(Roles.Member)]
    [InlineData(Roles.Musician)]
    [InlineData(Roles.BandLeader)]
    [InlineData(Roles.Serving)]
    public async Task Nobody_else_reads_or_writes_anything(string role)
    {
        var (_, elderEmail) = await factory.CreateUserAsync("Starsi", Roles.Elder);
        var (_, email) = await factory.CreateUserAsync("Zvedavec", role);
        using var elder = await factory.LoginAsAsync(elderEmail);
        using var other = await factory.LoginAsAsync(email);
        var task = await elder.PostJsonAsync<IdDto>("/api/elders/tasks", new { date = "2026-12-01", text = "Tajný úkol" });
        var person = await elder.PostJsonAsync<IdDto>("/api/elders/cases", new { kind = "Lost", subject = new { personIds = Array.Empty<Guid>(), text = "Někdo" } });

        foreach (var url in ReadUrls)
        {
            Assert.Equal(HttpStatusCode.OK, (await elder.GetAsync($"/api/elders/{url}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/elders/{url}")).StatusCode);
        }

        var id = Guid.NewGuid();
        HttpResponseMessage[] writes =
        [
            await other.PostAsync("/api/elders/meetings", new { date = "2030-01-01" }),
            await other.PutAsync($"/api/elders/meetings/{id}", new { date = "2030-01-01", startMinutes = 1200 }),
            await other.DeleteAsync($"/api/elders/meetings/{id}"),
            await other.PostAsync("/api/elders/items", new { topic = "x" }),
            await other.PutAsync($"/api/elders/items/{id}", new { topic = "x" }),
            await other.PostAsync($"/api/elders/items/{id}/move", new { }),
            await other.DeleteAsync($"/api/elders/items/{id}"),
            await other.PostAsync("/api/elders/cases", new { kind = "Lost", subject = new { text = "x" } }),
            await other.PutAsync($"/api/elders/cases/{person.Id}", new { note = "x" }),
            await other.DeleteAsync($"/api/elders/cases/{person.Id}"),
            await other.PostAsync("/api/elders/tasks", new { date = "2030-01-01", text = "x" }),
            await other.PutAsync($"/api/elders/tasks/{task.Id}", new { done = true }),
            await other.DeleteAsync($"/api/elders/tasks/{task.Id}"),
            await other.PostFileAsync("/api/elders/import", "a.xlsx", Workbook()),
        ];
        Assert.All(writes, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));

        using var anonymous = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/elders/tasks")).StatusCode);
    }

    [Fact]
    public async Task Access_cannot_be_granted_to_another_role()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        string[] permissions = [Permissions.PeopleDirectory, Permissions.EldersNotes];

        foreach (var role in Roles.Configurable.Where(r => r is not (Roles.Elder or Roles.Vicar)))
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync($"/api/admin/roles/{role}/permissions", new { permissions })).StatusCode);
        }
    }

    [Fact]
    public async Task Vicar_and_admin_have_access()
    {
        var (_, vicarEmail) = await factory.CreateUserAsync("Vikar", Roles.Vicar);
        using var vicar = await factory.LoginAsAsync(vicarEmail);
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        foreach (var url in ReadUrls)
        {
            Assert.Equal(HttpStatusCode.OK, (await vicar.GetAsync($"/api/elders/{url}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/elders/{url}")).StatusCode);
        }
    }

    [Fact]
    public async Task Mentioned_person_leaves_no_trace_outside_elders()
    {
        const string secret = "Utajeny-zaznam-7431";
        var (_, elderEmail) = await factory.CreateUserAsync("Starsi", Roles.Elder);
        var (mentionedId, mentionedEmail) = await factory.CreateUserAsync("Zminena");
        using var elder = await factory.LoginAsAsync(elderEmail);
        using var mentioned = await factory.LoginAsAsync(mentionedEmail);
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var who = new { personIds = new[] { mentionedId } };
        var church = await factory.GetOrganizationIdAsync();
        var auditBefore = await AuditCountAsync();
        var mailsBefore = factory.Emails.Sent.Count;

        var item = await elder.PostJsonAsync<IdDto>("/api/elders/cases", new { kind = "Question", subject = who });
        Assert.Equal(HttpStatusCode.NoContent, (await elder.PutAsync($"/api/elders/cases/{item.Id}", new { note = secret, responsible = who })).StatusCode);
        await elder.PostJsonAsync<IdDto>("/api/elders/tasks", new { date = "2026-12-01", who, text = secret });

        string[] pages =
        [
            "/api/account", "/api/me/people", "/api/people?search=Zminena", $"/api/people/{mentionedId}", $"/api/people/{mentionedId}/notes",
            $"/api/people/{mentionedId}/caregivers", "/api/schedule", "/api/schedule/my", "/api/chat", "/api/groups", "/api/role-requests/my",
        ];
        foreach (var page in pages)
        {
            Assert.DoesNotContain(secret, await (await mentioned.GetAsync(page)).Content.ReadAsStringAsync(), StringComparison.Ordinal);
            Assert.DoesNotContain(secret, await (await admin.GetAsync(page)).Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await mentioned.GetAsync("/api/elders/tasks/mine")).StatusCode);
        Assert.Equal(auditBefore, await AuditCountAsync());
        Assert.Equal(mailsBefore, factory.Emails.Sent.Count);

        // Ani databáze nemá od osoby na staršovstvo žádnou vazbu.
        var links = await factory.WithDbAsync(church, (db, _) => Task.FromResult(db.Model.GetEntityTypes()
            .Where(t => t.ClrType == typeof(ElderMeeting) || t.ClrType == typeof(ElderAgendaItem) || t.ClrType == typeof(ElderCase) || t.ClrType == typeof(ElderTask))
            .SelectMany(t => t.GetForeignKeys())
            .Count(k => k.PrincipalEntityType.ClrType == typeof(Domain.People.Person))));
        Assert.Equal(0, links);

        Task<int> AuditCountAsync() =>
            factory.WithDbAsync(church, (db, _) => db.AuditLog.CountAsync(a => a.TargetPersonId == mentionedId));
    }

    [Fact]
    public async Task New_meeting_is_prepared_and_a_topic_can_be_moved_into_it()
    {
        var (elderId, elderEmail) = await factory.CreateUserAsync("Agendista", Roles.Elder);
        using var elder = await factory.LoginAsAsync(elderEmail);

        var meetingId = (await elder.PostJsonAsync<IdDto>("/api/elders/meetings", new { date = "2031-01-07" })).Id;
        Assert.Equal(HttpStatusCode.Conflict, (await elder.PostAsync("/api/elders/meetings", new { date = "2031-01-07" })).StatusCode);

        var meeting = await MeetingAsync();
        Assert.Equal(20 * 60, meeting.StartMinutes);
        Assert.Equal([("Zamyšlení", 5), ("Co se stalo?", 50)], meeting.Items.Select(i => (i.Topic!, i.Minutes!.Value)));
        Assert.True(meeting.Items[1].Who.Everyone);

        // Dva lidé upraví naráz každý jiné pole – zůstane obojí.
        var first = $"/api/elders/items/{meeting.Items[0].Id}";
        Assert.Equal(HttpStatusCode.NoContent, (await elder.PutAsync(first, new { who = new { personIds = new[] { elderId } } })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await elder.PutAsync(first, new { comment = "Žalm 23", minutes = 0 })).StatusCode);

        var topic = (await elder.PostJsonAsync<IdDto>("/api/elders/items", new { topic = "Židle" })).Id;
        Assert.Contains((await AgendaAsync()).Backlog, i => i.Id == topic);
        Assert.Equal(HttpStatusCode.NoContent, (await elder.PostAsync($"/api/elders/items/{topic}/move", new { meetingId, position = 1 })).StatusCode);

        meeting = await MeetingAsync();
        Assert.Equal(["Zamyšlení", "Židle", "Co se stalo?"], meeting.Items.Select(i => i.Topic));
        Assert.Equal([elderId], meeting.Items[0].Who.PersonIds);
        Assert.Equal("Žalm 23", meeting.Items[0].Comment);
        Assert.Null(meeting.Items[0].Minutes);
        Assert.DoesNotContain((await AgendaAsync()).Backlog, i => i.Id == topic);

        Assert.Equal(HttpStatusCode.NoContent, (await elder.DeleteAsync($"/api/elders/meetings/{meetingId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elder.PutAsync(first, new { done = true })).StatusCode);

        Task<ElderAgendaDto> AgendaAsync() => elder.GetJsonAsync<ElderAgendaDto>("/api/elders/agenda?take=100");
        async Task<ElderMeetingDto> MeetingAsync() => (await AgendaAsync()).Meetings.Single(m => m.Id == meetingId);
    }

    [Fact]
    public async Task Elder_sees_own_open_tasks_and_those_for_everyone()
    {
        var (myId, myEmail) = await factory.CreateUserAsync("Ukolnik", Roles.Elder);
        var (otherId, _) = await factory.CreateUserAsync("Kolega", Roles.Elder);
        using var elder = await factory.LoginAsAsync(myEmail);
        var mine = await AddAsync("Moje", new { personIds = new[] { otherId, myId } });
        var all = await AddAsync("Všech", new { everyone = true, personIds = Array.Empty<Guid>() });
        await AddAsync("Kolegy", new { personIds = new[] { otherId } });
        var done = await AddAsync("Hotové", new { personIds = new[] { myId } });
        Assert.Equal(HttpStatusCode.NoContent, (await elder.PutAsync($"/api/elders/tasks/{done}", new { done = true })).StatusCode);

        var tasks = (await elder.GetJsonAsync<List<ElderTaskDto>>("/api/elders/tasks/mine")).Select(t => t.Id).ToList();

        Assert.Contains(mine, tasks);
        Assert.Contains(all, tasks);
        Assert.DoesNotContain(done, tasks);
        Assert.DoesNotContain("Kolegy", (await elder.GetJsonAsync<List<ElderTaskDto>>("/api/elders/tasks/mine")).Select(t => t.Text));
        Assert.Equal(HttpStatusCode.NotFound, (await elder.PostAsync("/api/elders/tasks", new { date = "2026-12-01", text = "x", who = new { personIds = new[] { Guid.NewGuid() } } })).StatusCode);

        async Task<Guid> AddAsync(string text, object who) =>
            (await elder.PostJsonAsync<IdDto>("/api/elders/tasks", new { date = "2026-12-01", who, text })).Id;
    }

    [Fact]
    public async Task Sheet_is_previewed_then_imported_and_repeating_it_changes_nothing()
    {
        var (elderId, elderEmail) = await factory.CreateUserAsync("Importer", Roles.Elder);
        using var elder = await factory.LoginAsAsync(elderEmail);

        var preview = await ImportAsync(commit: false);
        Assert.Equal((false, 1, 2, 1, 1, 1, 0), (preview.Committed, preview.Meetings, preview.Items, preview.Topics, preview.Cases, preview.Tasks, preview.Skipped));
        Assert.Equal(["Přezdívka"], preview.UnknownNames);
        Assert.DoesNotContain((await elder.GetJsonAsync<ElderAgendaDto>("/api/elders/agenda?take=100")).Meetings, m => m.Date == new DateOnly(2032, 1, 6));

        Assert.True((await ImportAsync(commit: true)).Committed);
        var meeting = (await elder.GetJsonAsync<ElderAgendaDto>("/api/elders/agenda?take=100")).Meetings.Single(m => m.Date == new DateOnly(2032, 1, 6));
        Assert.Equal(["Zamyšlení", "Budova"], meeting.Items.Select(i => i.Topic));
        Assert.Equal([elderId], meeting.Items[0].Who.PersonIds);
        Assert.Contains(await elder.GetJsonAsync<List<ElderTaskDto>>("/api/elders/tasks/mine"), t => t.Text == "Úkol ze sheetu");

        var again = await ImportAsync(commit: true);
        Assert.Equal((0, 0, 0, 0, 0, 4), (again.Meetings, again.Items, again.Topics, again.Cases, again.Tasks, again.Skipped));

        Assert.Equal(HttpStatusCode.BadRequest, (await elder.PostFileAsync("/api/elders/import", "a.xlsx", "PK\u0003\u0004 nic"u8.ToArray())).StatusCode);

        async Task<ElderImportResultDto> ImportAsync(bool commit)
        {
            using var form = new MultipartFormDataContent
            {
                { new ByteArrayContent(Workbook()), "file", "sheet.xlsx" },
                { new StringContent(commit ? "true" : "false"), "commit" },
                { new StringContent(commit ? JsonSerializer.Serialize(new Dictionary<string, Guid> { ["Přezdívka"] = elderId }) : ""), "aliases" },
            };
            var token = JsonDocument.Parse(await elder.Http.GetStringAsync("/api/auth/antiforgery")).RootElement.GetProperty("token").GetString();
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/elders/import") { Content = form };
            request.Headers.Add("X-XSRF-TOKEN", token);
            var response = await elder.Http.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return JsonSerializer.Deserialize<ElderImportResultDto>(await response.Content.ReadAsStringAsync(), ApiClient.Json)!;
        }
    }

    /// <summary>Malý sheet se stejnými listy jako ten skutečný (48219 = 6. 1. 2032).</summary>
    private static byte[] Workbook()
    {
        string[][][] sheets =
        [
            [
                ["", "Téma", "", "Komentáře", "Čas (min)", "Kdy začne?", "Hotovo", "Rozhodnutí/Poznámky"],
                ["48219", "Zamyšlení", "Přezdívka", "", "5", "0.8333333", "0", "", "", "", "Téma na příště"],
                ["48219", "Budova", "Všichni", "", "15", "0.84", "1", "Schváleno"],
            ],
            [
                ["Otazníky", "1. Stupeň", "", "", "", "Noví lidé"],
                ["Někdo Neznámý", "Přezdívka"],
            ],
            [
                ["Datum", "Kdo", "Vyřešeno?", "Úkol", "Poznámky"],
                ["6.1.2032", "Přezdívka", "0", "Úkol ze sheetu"],
            ],
        ];

        const string ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
        var files = new Dictionary<string, string>
        {
            ["xl/workbook.xml"] =
                $"<workbook {ns} xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>"
                + string.Concat(sheets.Select((_, i) => $"<sheet name=\"L{i}\" sheetId=\"{i + 1}\" r:id=\"r{i}\"/>")) + "</sheets></workbook>",
            ["xl/_rels/workbook.xml.rels"] =
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                + string.Concat(sheets.Select((_, i) => $"<Relationship Id=\"r{i}\" Target=\"worksheets/s{i}.xml\"/>")) + "</Relationships>",
        };
        for (var i = 0; i < sheets.Length; i++)
        {
            var rows = sheets[i].Select((row, r) => $"<row r=\"{r + 1}\">" + string.Concat(row.Select((value, c) => Cell(value, $"{(char)('A' + c)}{r + 1}"))) + "</row>");
            files[$"xl/worksheets/s{i}.xml"] = $"<worksheet {ns}><sheetData>{string.Concat(rows)}</sheetData></worksheet>";
        }

        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in files)
            {
                using var writer = new StreamWriter(zip.CreateEntry(path).Open(), Encoding.UTF8);
                writer.Write(content);
            }
        }

        return stream.ToArray();

        static string Cell(string value, string reference) =>
            double.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out _)
                ? $"<c r=\"{reference}\"><v>{value}</v></c>"
                : $"<c r=\"{reference}\" t=\"inlineStr\"><is><t>{value}</t></is></c>";
    }
}
