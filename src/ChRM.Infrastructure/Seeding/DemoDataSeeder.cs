using ChRM.Application.Abstractions;
using ChRM.Domain.Access;
using ChRM.Domain.Groups;
using ChRM.Domain.Notes;
using ChRM.Domain.People;
using ChRM.Infrastructure.Identity;
using ChRM.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Seeding;

/// <summary>
/// Smyšlená demo data pro lokální vývoj (jen Development): vedoucí, člen-hudebník, nečlenové,
/// skupinka s docházkou. Všechny demo účty mají heslo z Bootstrap:DevelopmentPassword.
/// </summary>
internal static class DemoDataSeeder
{
    public static async Task SeedAsync(
        ChrmDbContext db,
        IAccountService accounts,
        UserManager<AppUser> userManager,
        string password,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var services = await db.ServiceTypes.ToDictionaryAsync(s => s.Code, cancellationToken);

        var leader = Person.Create("Petr", "Vedoucí", "vedouci@chrm.local", MembershipStatus.Member, today.AddYears(-5), now);
        var musician = Person.Create("Marie", "Hudebníková", "hudebnik@chrm.local", MembershipStatus.Member, today.AddYears(-2), now);
        var member = Person.Create("Jan", "Člen", "clen@chrm.local", MembershipStatus.Member, today.AddYears(-1), now);
        var newcomer = Person.Create("Eva", "Nováčková", null, MembershipStatus.NonMember, today.AddDays(-20), now);
        var visitor = Person.Create("Tomáš", "Host", null, MembershipStatus.NonMember, today.AddDays(-60), now);

        foreach (var person in new[] { leader, musician, member })
        {
            person.GrantAccess(now);
        }

        db.People.AddRange(leader, musician, member, newcomer, visitor);
        musician.AssignService(services["hudebnik"], today.AddYears(-1), leader.Id);
        leader.AssignService(services["kazatel"], today.AddYears(-3), leader.Id);
        member.AssignService(services["vitac"], today.AddMonths(-6), leader.Id);
        member.AssignService(services["kava"], today.AddMonths(-2), leader.Id);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var person in new[] { leader, musician, member })
        {
            await accounts.EnsureAccountAsync(person, cancellationToken);
            var user = await userManager.Users.FirstAsync(u => u.PersonId == person.Id, cancellationToken);
            await userManager.AddPasswordAsync(user, password);
            user.EmailConfirmed = true;
            await userManager.UpdateAsync(user);
        }

        await accounts.AddToRoleAsync(leader.Id, Roles.Leader, cancellationToken);

        var group = SmallGroup.Create("Skupinka Vinohrady", "Čtvrteční večery u Petra", DayOfWeek.Thursday, leader.Id, now);
        group.AddMember(musician.Id, today.AddMonths(-6));
        group.AddMember(member.Id, today.AddMonths(-6));
        group.AddMember(newcomer.Id, today.AddDays(-14));
        db.Groups.Add(group);

        var thisWeek = AttendanceRecord.WeekStartOf(today);
        for (var week = 1; week <= 6; week++)
        {
            var weekStart = thisWeek.AddDays(-7 * week);
            db.Attendance.Add(AttendanceRecord.Create(group.Id, musician.Id, weekStart, week != 3, leader.Id, now));
            db.Attendance.Add(AttendanceRecord.Create(group.Id, member.Id, weekStart, week % 2 == 0, leader.Id, now));
        }

        db.CareAssignments.Add(CareAssignment.Create(newcomer.Id, member.Id, today.AddDays(-14)));
        db.Notes.Add(PersonNote.Create(newcomer.Id, member.Id, "Poprvé na skupince, zajímá se o kurz Alfa.", now));
        await db.SaveChangesAsync(cancellationToken);
    }
}
