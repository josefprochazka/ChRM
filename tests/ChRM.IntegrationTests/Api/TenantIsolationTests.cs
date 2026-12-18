using System.Net;
using ChRM.Domain.Organizations;
using ChRM.Domain.People;
using ChRM.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ChRM.IntegrationTests.Api;

/// <summary>Data jednoho společenství nesmí nikdy uniknout do jiného (globální filtr dotazů + interceptor).</summary>
[Collection(ApiTestGroup.Name)]
public sealed class TenantIsolationTests(ChrmApiFactory factory)
{
    [Fact]
    public async Task Admin_never_sees_people_of_another_organization()
    {
        var otherOrganization = Organization.Create("Jiné společenství", null, null, DateTimeOffset.UtcNow);
        await factory.WithDbAsync(null, async (db, _) =>
        {
            db.Organizations.Add(otherOrganization);
            await db.SaveChangesAsync();
            return 0;
        });
        var foreignPersonId = await factory.WithDbAsync(otherOrganization.Id, async (db, _) =>
        {
            var person = Person.Create("Cizí", "Tajný", "cizi@jinde.cz", MembershipStatus.Member, null, DateTimeOffset.UtcNow);
            db.People.Add(person);
            await db.SaveChangesAsync();
            return person.Id;
        });

        using var admin = await factory.LoginAsAsync("admin@chrm.local");

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/people/{foreignPersonId}")).StatusCode);
        Assert.DoesNotContain("Tajný", await (await admin.GetAsync("/api/people?search=Tajn")).Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/people/{foreignPersonId}")).StatusCode);
    }

    [Fact]
    public async Task Writing_into_another_organization_is_refused_by_the_interceptor()
    {
        var myOrganizationId = await factory.GetOrganizationIdAsync();
        var otherOrganization = Organization.Create("Třetí společenství", null, null, DateTimeOffset.UtcNow);
        await factory.WithDbAsync(null, async (db, _) =>
        {
            db.Organizations.Add(otherOrganization);
            await db.SaveChangesAsync();
            return 0;
        });
        var foreignPersonId = await factory.WithDbAsync(otherOrganization.Id, async (db, _) =>
        {
            var person = Person.Create("Cizí", "Člověk", null, MembershipStatus.Member, null, DateTimeOffset.UtcNow);
            db.People.Add(person);
            await db.SaveChangesAsync();
            return person.Id;
        });

        // I kdyby se kód pokusil filtr obejít, uložení změny cizích dat selže.
        await Assert.ThrowsAsync<InvalidOperationException>(() => factory.WithDbAsync(myOrganizationId, async (db, _) =>
        {
            var foreign = await db.People.IgnoreQueryFilters().SingleAsync(p => p.Id == foreignPersonId);
            foreign.Archive(DateTimeOffset.UtcNow);
            return await db.SaveChangesAsync();
        }));
    }
}
