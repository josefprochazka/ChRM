using System.Reflection;
using ChRM.Domain.Audit;
using ChRM.Domain.Bands;
using ChRM.Domain.Bible;
using ChRM.Domain.Songs;
using ChRM.Domain.Elders;
using ChRM.Domain.Chat;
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

    public DbSet<RoleRequest> RoleRequests => Set<RoleRequest>();

    public DbSet<ServiceType> ServiceTypes => Set<ServiceType>();

    public DbSet<PersonService> PersonServices => Set<PersonService>();

    public DbSet<SmallGroup> Groups => Set<SmallGroup>();

    public DbSet<GroupMembership> GroupMemberships => Set<GroupMembership>();

    public DbSet<AttendanceRecord> Attendance => Set<AttendanceRecord>();

    public DbSet<PersonNote> Notes => Set<PersonNote>();

    public DbSet<CareAssignment> CareAssignments => Set<CareAssignment>();

    public DbSet<ElderNote> ElderNotes => Set<ElderNote>();

    public DbSet<ElderMeeting> ElderMeetings => Set<ElderMeeting>();

    public DbSet<ElderAgendaItem> ElderAgendaItems => Set<ElderAgendaItem>();

    public DbSet<ElderCase> ElderCases => Set<ElderCase>();

    public DbSet<ElderTask> ElderTasks => Set<ElderTask>();

    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    public DbSet<Push.PushDevice> PushDevices => Set<Push.PushDevice>();

    public DbSet<Push.PushKey> PushKeys => Set<Push.PushKey>();

    public DbSet<Song> Songs => Set<Song>();

    public DbSet<SongPlay> SongPlays => Set<SongPlay>();

    public DbSet<Band> Bands => Set<Band>();

    public DbSet<BandMember> BandMembers => Set<BandMember>();

    public DbSet<BandRotation> BandRotations => Set<BandRotation>();

    public DbSet<BandRotationChange> BandRotationChanges => Set<BandRotationChange>();

    public DbSet<BibleReading> BibleReadings => Set<BibleReading>();

    public DbSet<BibleBookmark> BibleBookmarks => Set<BibleBookmark>();

    public DbSet<BibleComment> BibleComments => Set<BibleComment>();

    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    public DbSet<ScheduleColumn> ScheduleColumns => Set<ScheduleColumn>();

    public DbSet<ScheduleDay> ScheduleDays => Set<ScheduleDay>();

    public DbSet<ScheduleEntry> ScheduleEntries => Set<ScheduleEntry>();

    public DbSet<ScheduleEntryPerson> ScheduleEntryPeople => Set<ScheduleEntryPerson>();

    public DbSet<Unavailability> Unavailability => Set<Unavailability>();

    /// <summary>Čte se při každém dotazu (EF ho parametrizuje), ne jednou při sestavení modelu.</summary>
    private Guid? CurrentOrganizationId => tenant.OrganizationId;

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        BumpVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        BumpVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Optimistická souběžnost: změněná osoba dostane novou verzi. EF do UPDATE přidá WHERE Version = původní,
    /// takže když ji mezitím uložil někdo jiný, změní se 0 řádků → DbUpdateConcurrencyException (→ 409).
    /// </summary>
    private void BumpVersions()
    {
        foreach (var entry in ChangeTracker.Entries<Person>().Where(e => e.State == EntityState.Modified))
        {
            var version = entry.Property(p => p.Version);
            version.CurrentValue = unchecked(version.OriginalValue + 1);
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Provider MySQL neumí spolehlivě DateOnly a DateTimeOffset → explicitní převody.
        // Časy se ukládají v UTC na mikrosekundy (výchozí MySQL datetime je jen na celé sekundy).
        configurationBuilder.Properties<DateOnly>().HaveConversion<DateOnlyConverter>().HaveColumnType("date");
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime(6)");
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(ChrmDbContext).Assembly);

        // Textové sloupce bez vlastní kolace porovnávají přesně (nezávisle na výchozí kolaci databáze).
        foreach (var property in builder.Model.GetEntityTypes()
                     .SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(string) && p.GetCollation() is null))
        {
            property.SetCollation(Configurations.ChrmCollations.Exact);
        }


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
