using System.Net;
using System.Net.Http.Json;
using System.Text;
using ChRM.Application.Songs;
using ChRM.Domain.Access;
using ChRM.Domain.Organizations;
using ChRM.IntegrationTests.Infrastructure;

namespace ChRM.IntegrationTests.Api;

/// <summary>Modul Písně, role Hudebník a zapínání modulů kostela.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class SongsAndModulesTests(ChrmApiFactory factory)
{
    [Fact]
    public async Task Musician_reads_songs_and_bands_but_cannot_edit_or_see_people()
    {
        var (_, email) = await factory.CreateUserAsync("Misa", Roles.Musician);
        using var musician = await factory.LoginAsAsync(email);

        Assert.Equal(HttpStatusCode.OK, (await musician.GetAsync("/api/songs")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await musician.GetAsync("/api/bands")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await musician.PostAsync("/api/songs", new { name = "Nová píseň" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await musician.GetAsync("/api/people")).StatusCode);
    }

    [Fact]
    public async Task Plain_member_does_not_see_songs()
    {
        var (_, email) = await factory.CreateUserAsync("Petr", Roles.Member);
        using var member = await factory.LoginAsAsync(email);

        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/songs")).StatusCode);
    }

    [Fact]
    public async Task Disabled_module_is_forbidden_for_everyone_until_enabled_again()
    {
        var (_, email) = await factory.CreateUserAsync("Hana", Roles.Musician);
        using var musician = await factory.LoginAsAsync(email);
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        try
        {
            var off = ChurchModules.All.Where(m => m != ChurchModules.Songs).ToArray();
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsync("/api/church/modules", new { modules = off })).StatusCode);

            Assert.Equal(HttpStatusCode.Forbidden, (await musician.GetAsync("/api/songs")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/songs")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await musician.GetAsync("/api/bands")).StatusCode);
        }
        finally
        {
            await admin.PutAsync("/api/church/modules", new { modules = ChurchModules.All });
        }

        Assert.Equal(HttpStatusCode.OK, (await musician.GetAsync("/api/songs")).StatusCode);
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
    public async Task Duplicate_song_name_is_rejected()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        var response = await admin.PostAsync("/api/songs", new { name = "jak VELKY jsi" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Band_leader_may_record_songs()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var (personId, email) = await factory.CreateUserAsync("Ondra", Roles.Musician);
        var band = await admin.PostJsonAsync<IdResponse>("/api/bands", new { name = "Testovací kapela" });
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/bands/{band.Id}/members/{personId}", new { instrument = "kytara", isLeader = true })).StatusCode);

        using var leader = await factory.LoginAsAsync(email);
        var songs = await leader.GetJsonAsync<List<SongListItemDto>>("/api/songs");

        var response = await leader.PutAsync("/api/songs/plays", new { date = "2026-12-20", songIds = new[] { songs[0].Id } });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private sealed record IdResponse(Guid Id);
}
