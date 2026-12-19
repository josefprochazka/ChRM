using System.Reflection;
using ChRM.Domain.Audit;
using ChRM.Domain.Elders;
using ChRM.Domain.Groups;
using ChRM.Domain.Notes;
using ChRM.Domain.Organizations;
using ChRM.Domain.People;
using ChRM.Domain.Schedule;
using ChRM.Domain.Services;
using ChRM.Infrastructure.Identity;
using ChRM.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence;

public sealed class ChrmDbContext(DbContextOptions<ChrmDbContext> options, ITenantContext tenant)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    /// <summary>Název globálního filtru – dá se cíleně vypnout přes IgnoreQueryFilters([TenantFilter]).</summary>
    public const string TenantFilter = "Tenant";

    private static readonly MethodInfo ApplyTenantFilterMethod =
        typeof(ChrmDbContext).GetMethod(nameof(ApplyTenantFilter), BindingFlags.NonPublic | BindingFlags.Instance)!;

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<JoinRequest> JoinRequests => Set<JoinRequest>();

    public DbSet<Person> People => Set<Person>();

    public DbSet<ServiceType> ServiceTypes => Set<ServiceType>();

    public DbSet<PersonService> PersonServices => Set<PersonService>();

    public DbSet<SmallGroup> Groups => Set<SmallGroup>();

    public DbSet<GroupMembership> GroupMemberships => Set<GroupMembership>();

    public DbSet<AttendanceRecord> Attendance => Set<AttendanceRecord>();

    public DbSet<PersonNote> Notes => Set<PersonNote>();

    public DbSet<CareAssignment> CareAssignments => Set<CareAssignment>();

    public DbSet<ElderNote> ElderNotes => Set<ElderNote>();

    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    public DbSet<ScheduleColumn> ScheduleColumns => Set<ScheduleColumn>();

    public DbSet<ScheduleDay> ScheduleDays => Set<ScheduleDay>();

    public DbSet<ScheduleEntry> ScheduleEntries => Set<ScheduleEntry>();

    public DbSet<ScheduleEntryPerson> ScheduleEntryPeople => Set<ScheduleEntryPerson>();

    public DbSet<Unavailability> Unavailability => Set<Unavailability>();

    /// <summary>Čte se při každém dotazu (EF ho parametrizuje), ne jednou při sestavení modelu.</summary>
    private Guid? CurrentOrganizationId => tenant.OrganizationId;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Hledání bez ohledu na diakritiku („novak“ najde „Novák“).
        builder.HasPostgresExtension("unaccent");

        builder.ApplyConfigurationsFromAssembly(typeof(ChrmDbContext).Assembly);

        foreach (var entityType in builder.Model.GetEntityTypes()
                     .Where(t => typeof(IOrganizationScoped).IsAssignableFrom(t.ClrType))
                     .ToList())
        {
            ApplyTenantFilterMethod.MakeGenericMethod(entityType.ClrType).Invoke(this, [builder]);
        }
    }

    // Ukázka: multi-tenant izolace přes EF Core global query filter (pojmenovaný filtr, EF Core 10) –
    // každý dotaz na data kostela automaticky dostane WHERE "OrganizationId" = @currentOrg.
    private void ApplyTenantFilter<TEntity>(ModelBuilder builder)
        where TEntity : class, IOrganizationScoped
    {
        builder.Entity<TEntity>().HasQueryFilter(TenantFilter, e => e.OrganizationId == CurrentOrganizationId);
        builder.Entity<TEntity>().HasIndex(e => e.OrganizationId);
        builder.Entity<TEntity>().HasOne<Organization>().WithMany().HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}
