using ChRM.Domain.Access;
using ChRM.Domain.Bands;
using ChRM.Domain.Groups;
using ChRM.Domain.Notes;
using ChRM.Domain.Organizations;
using ChRM.Domain.People;
using ChRM.Domain.Schedule;
using ChRM.Domain.Songs;
using ChRM.Infrastructure.Identity;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Seeding;

/// <summary>
/// Ukázkový kostel pro lokální vývoj (jen Development) – smyšlení lidé, vyplněný rozpis na pár týdnů dozadu
/// i dopředu, volná místa, skupinka. Demo účty mají heslo z Bootstrap:DevelopmentPassword.
/// </summary>
internal static class DemoDataSeeder
{
    private static readonly string[] Songs =
    [
        "Svatý, svatý, svatý", "Velký Bůh", "Milost", "Pán je můj pastýř", "Jsi světlo", "Chvalte Hospodina",
        "Má naděje", "Ty jsi Král", "Bůh je láska", "Kříž", "Vzkříšený", "Věrný",
    ];

    private static readonly string[] Stories =
    [
        "Noe a archa", "David a Goliáš", "Daniel v jámě lvové", "Jonáš", "Zacheus", "Dobrý Samaritán",
        "Ztracená ovce", "Narození Ježíše", "Jákob a Ezau", "Josef v Egyptě", "Rút", "Gedeon",
    ];

    public static async Task SeedAsync(
        ChrmDbContext db,
        TenantContext tenant,
        UserManager<AppUser> userManager,
        AppUser admin,
        string password,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var (church, founder) = ChurchSetup.Create(db, tenant, admin, "Kostel Ukázka", "Praha", now);
        await db.SaveChangesAsync(cancellationToken);

        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var services = await db.ServiceTypes.ToDictionaryAsync(s => s.Code, cancellationToken);

        Person Add(string first, string last, string? email, MembershipStatus status, params string[] serviceCodes)
        {
            var person = Person.Create(first, last, email, status, today.AddYears(-2), now);
            db.People.Add(person);
            foreach (var code in serviceCodes)
            {
                person.AssignService(services[code], today.AddYears(-1), founder.Id);
            }

            return person;
        }

        var jan = Add("Jan", "Novák", "vedouci@chrm.local", MembershipStatus.Member, "technika", "starsi", "vedouci-skupinky");
        var marie = Add("Marie", "Dvořáková", "clen@chrm.local", MembershipStatus.Member, "hudebnik", "vyznavac");
        var david = Add("David", "Černý", null, MembershipStatus.Member, "hudebnik", "vedouci-kapely");
        var tomas = Add("Tomáš", "Král", null, MembershipStatus.Member, "technika");
        var eva = Add("Eva", "Malá", null, MembershipStatus.Member, "detska-sluzba");
        var lucie = Add("Lucie", "Horáková", null, MembershipStatus.Member, "detska-sluzba", "vitac");
        var ondrej = Add("Ondřej", "Beneš", null, MembershipStatus.Member, "tlumocnik");
        var anna = Add("Anna", "Veselá", null, MembershipStatus.Member, "vitac", "kava", "vyznavac");
        var klara = Add("Klára", "Pokorná", null, MembershipStatus.Member, "vitac", "detska-sluzba");
        var pavel = Add("Pavel", "Marek", null, MembershipStatus.Member, "tlumocnik");
        var tereza = Add("Tereza", "Šťastná", null, MembershipStatus.NonMember);
        tereza.FillMissing(null, today.AddDays(-20), now);

        foreach (var (person, role) in new[] { (jan, Roles.Member), (marie, Roles.Member) })
        {
            var user = new AppUser
            {
                Id = Guid.CreateVersion7(),
                UserName = person.Email,
                Email = person.Email,
                EmailConfirmed = true,
                FirstName = person.FirstName,
                LastName = person.LastName,
                LockoutEnabled = true,
                CreatedAt = now,
                CurrentOrganizationId = tenant.OrganizationId,
            };
            await userManager.CreateAsync(user, password);
            person.LinkUser(user.Id, now);
            person.GrantAccess(now);
            person.SetRoles([role], now);
        }

        await db.SaveChangesAsync(cancellationToken);

        // Rozpis: 4 neděle zpátky, 8 dopředu. Poslední tři neděle mají volná místa (samopřihlášení).
        var columns = await db.ScheduleColumns.OrderBy(c => c.SortOrder).ToListAsync(cancellationToken);
        var byService = columns.Where(c => c.ServiceTypeId is not null).ToDictionary(c => c.ServiceTypeId!.Value);
        var textColumns = columns.Where(c => c.Kind == ScheduleColumnKind.Text).ToList();
        // Kázání nemá štítek – kdo káže, je vidět v rozpisu.
        var sermon = columns.First(c => c.Kind == ScheduleColumnKind.People && c.ServiceTypeId is null);
        Person[] preachers = [jan, pavel, founder];
        var rotation = new Dictionary<string, Person[]>
        {
            ["hudebnik"] = [marie, david],
            ["vyznavac"] = [anna, marie],
            ["detska-sluzba"] = [eva, lucie, klara],
            ["tlumocnik"] = [ondrej, pavel],
            ["technika"] = [tomas, jan],
            ["vitac"] = [anna, lucie, klara],
        };

        var firstSunday = today.AddDays(-(int)today.DayOfWeek - 28);
        for (var week = 0; week < 12; week++)
        {
            var date = firstSunday.AddDays(7 * week);
            var day = ScheduleDay.Create(date, false);
            db.ScheduleDays.Add(day);
            var sparse = week >= 9;
            day.GetOrAddEntry(sermon.Id).SetPeople([preachers[week % preachers.Length].Id]);

            foreach (var (code, people) in rotation)
            {
                if (!byService.TryGetValue(services[code].Id, out var column) || (sparse && code is "vitac" or "technika" or "detska-sluzba"))
                {
                    continue;
                }

                var first = people[week % people.Length];
                var ids = code is "vitac" or "detska-sluzba"
                    ? new[] { first.Id, people[(week + 1) % people.Length].Id }
                    : [first.Id];
                day.GetOrAddEntry(column.Id).SetPeople(ids);
            }

            if (!sparse)
            {
                for (var i = 0; i < textColumns.Count; i++)
                {
                    var column = textColumns[i];
                    var text = column.Name.Contains("Příběh", StringComparison.Ordinal)
                        ? Stories[(week + i) % Stories.Length]
                        : Songs[(week * 3 + i) % Songs.Length];
                    day.GetOrAddEntry(column.Id).SetText(text);
                }
            }

            if (week == 6)
            {
                day.SetInfo("Rodinná bohoslužba", "Po bohoslužbě společný oběd");
            }
        }

        db.Unavailability.Add(Unavailability.Create(marie.Id, firstSunday.AddDays(7 * 7), "Dovolená"));

        var group = SmallGroup.Create("Skupinka Vinohrady", "Čtvrteční večery", DayOfWeek.Thursday, jan.Id, now);
        group.AddMember(marie.Id, today.AddMonths(-6));
        group.AddMember(david.Id, today.AddMonths(-6));
        group.AddMember(tereza.Id, today.AddDays(-14));
        db.Groups.Add(group);
        db.CareAssignments.Add(CareAssignment.Create(tereza.Id, marie.Id, today.AddDays(-14)));
        db.Notes.Add(PersonNote.Create(tereza.Id, jan.Id, "Poprvé na skupince, zajímá se o kurz Alfa.", now));

        var band = Band.Create("Nedělní kapela", null, now);
        band.SetMember(david.Id, "kytara", isLeader: true);
        band.SetMember(marie.Id, "zpěv", isLeader: false);
        db.Bands.Add(band);

        string[] songNames = ["Ať požehnán je Bůh", "Jak velký jsi", "Milost úžasná", "Ty jsi můj Pán", "Svatý, svatý, svatý"];
        var songs = songNames.Select(name => Song.Create(name, now)).ToList();
        db.Songs.AddRange(songs);
        for (var week = 1; week <= 6; week++)
        {
            var sunday = today.AddDays(-(int)today.DayOfWeek - (7 * week));
            var position = 0;
            foreach (var song in songs.Where((_, i) => (i + week) % 2 == 0))
            {
                db.SongPlays.Add(SongPlay.Create(song.Id, sunday, ++position));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
