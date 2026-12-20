using System.Net;
using System.Text.Json;
using ChRM.Domain.People;
using ChRM.IntegrationTests.Infrastructure;

namespace ChRM.IntegrationTests.Api;

/// <summary>Chování závislé na databázi (MySQL): kolace, souběžné změny, přesné porovnání tokenů.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class DatabaseBehaviorTests(ChrmApiFactory factory)
{
    [Fact]
    public async Task People_search_ignores_case_and_diacritics()
    {
        var personId = await AddPersonAsync("Šárka", "Kůňová");
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        // Háčky (Š, Č, Ř, Ž) i čárky/kroužky, velká i malá písmena.
        foreach (var search in new[] { "kunova", "SARKA", "sarka kunova" })
        {
            var body = await (await admin.GetAsync($"/api/people?search={Uri.EscapeDataString(search)}")).Content.ReadAsStringAsync();
            Assert.True(body.Contains(personId.ToString(), StringComparison.OrdinalIgnoreCase), $"{search}: {body}");
        }
    }

    [Fact]
    public async Task Second_save_with_stale_version_is_a_conflict()
    {
        var personId = await AddPersonAsync("Souběžný", "Test");
        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        using var detail = JsonDocument.Parse(await (await admin.GetAsync($"/api/people/{personId}")).Content.ReadAsStringAsync());
        var version = detail.RootElement.GetProperty("version").GetString();

        var request = new { firstName = "Souběžný", lastName = "Změněný", email = (string?)null, phone = (string?)null, membershipStatus = "Member", firstVisitOn = (string?)null, version };
        Assert.True((await admin.PutAsync($"/api/people/{personId}", request)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsync($"/api/people/{personId}", request)).StatusCode);
    }

    [Fact]
    public async Task Invite_codes_compare_exactly_not_case_insensitively()
    {
        using var admin = await factory.LoginAsAsync("admin@chrm.local");
        var organizationId = await factory.GetOrganizationIdAsync();
        var code = await factory.WithDbAsync(null, (db, _) =>
            Task.FromResult(db.Organizations.Where(o => o.Id == organizationId).Select(o => o.InviteCode).Single()));

        // Kód s prohozenou velikostí písmen nesmí najít kostel (výchozí kolace serveru by ho našla).
        var swapped = new string([.. code!.Select(c => char.IsUpper(c) ? char.ToLowerInvariant(c) : char.ToUpperInvariant(c))]);
        if (swapped == code)
        {
            return; // kód bez písmen – není co ověřovat
        }

        var found = await factory.WithDbAsync(null, (db, _) =>
            Task.FromResult(db.Organizations.Any(o => o.InviteCode == swapped)));
        Assert.False(found);
    }

    private async Task<Guid> AddPersonAsync(string firstName, string lastName)
    {
        var organizationId = await factory.GetOrganizationIdAsync();
        return await factory.WithDbAsync(organizationId, async (db, _) =>
        {
            var person = Person.Create(firstName, lastName, null, MembershipStatus.Member, null, DateTimeOffset.UtcNow);
            db.People.Add(person);
            await db.SaveChangesAsync();
            return person.Id;
        });
    }
}
