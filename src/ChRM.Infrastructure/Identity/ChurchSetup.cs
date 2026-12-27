using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.Domain.Organizations;
using ChRM.Domain.People;
using ChRM.Domain.Schedule;
using ChRM.Domain.Services;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Tenancy;

namespace ChRM.Infrastructure.Identity;

/// <summary>Nový kostel i s výchozími službami a sloupci rozpisu (podle osvědčeného sheetu) – hned k použití.</summary>
internal static class ChurchSetup
{
    public static (Organization Church, Person Founder) Create(
        ChrmDbContext db, TenantContext tenant, AppUser founderUser, string name, string? city, DateTimeOffset now)
    {
        var church = Organization.Create(name, city, founderUser.Id, now);
        db.Organizations.Add(church);
        tenant.Use(church.Id);

        var services = ChurchDefaults.ServiceTypes()
            .Select(s => ServiceType.Create(s.Code, s.Name, null, s.Kind, s.Color))
            .ToList();
        db.ServiceTypes.AddRange(services);

        var order = 0;
        foreach (var template in ChurchDefaults.ScheduleColumns())
        {
            var serviceId = services.FirstOrDefault(s => s.Code == template.ServiceCode)?.Id;
            var secondServiceId = services.FirstOrDefault(s => s.Code == template.SecondServiceCode)?.Id;
            db.ScheduleColumns.Add(ScheduleColumn.Create(
                template.Name, template.Hint, template.Color, template.Kind, order++, serviceId, template.AllowSelfSignup, secondServiceId, template.AllowOthers));
        }

        var founder = Person.Create(founderUser.FirstName, founderUser.LastName, founderUser.Email, MembershipStatus.Member, null, now);
        founder.LinkUser(founderUser.Id, now);
        founder.GrantAccess(now);
        founder.SetRoles([Roles.Admin], now);
        founder.MarkPrivacyNoticeSeen(now);
        db.People.Add(founder);
        db.AuditLog.Add(AuditLogEntry.Create(AuditAction.ChurchCreated, founder.Id, null, null, now));

        founderUser.CurrentOrganizationId = church.Id;
        return (church, founder);
    }
}
