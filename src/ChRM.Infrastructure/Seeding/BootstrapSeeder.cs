using ChRM.Application.Abstractions;
using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.Domain.Organizations;
using ChRM.Domain.People;
using ChRM.Domain.Services;
using ChRM.Infrastructure.Identity;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ChRM.Infrastructure.Seeding;

public sealed class BootstrapOptions
{
    public const string SectionName = "Bootstrap";

    /// <summary>E-mail prvního admina – mimo zdrojový kód (user-secrets, .env, Key Vault).</summary>
    public string? AdminEmail { get; set; }

    public string AdminFirstName { get; set; } = "Správce";

    public string AdminLastName { get; set; } = "Aplikace";

    public string OrganizationName { get; set; } = "Naše společenství";

    public bool SendInvitation { get; set; } = true;

    /// <summary>Jen pro lokální vývoj: heslo adminovi a demo data. V produkci se ignoruje.</summary>
    public string? DevelopmentPassword { get; set; }

    public bool DevelopmentDemoData { get; set; }
}

/// <summary>
/// Při prvním spuštění založí společenství, role, výchozí služby a prvního admina.
/// Idempotentní: když už společenství existuje, nedělá nic (kromě zajištění rolí).
/// </summary>
internal sealed partial class BootstrapSeeder(
    ChrmDbContext db,
    TenantContext tenant,
    RoleManager<IdentityRole<Guid>> roleManager,
    UserManager<AppUser> userManager,
    IAccountService accounts,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IHostEnvironment environment,
    IOptions<BootstrapOptions> options,
    ILogger<BootstrapSeeder> logger)
{
    private static readonly (string Code, string Name)[] DefaultServiceTypes =
    [
        ("kazatel", "Kazatel"),
        ("vitac", "Vítač"),
        ("kava", "Káva"),
        ("hudebnik", "Hudebník"),
        ("technika", "Technika"),
        ("detska-sluzba", "Dětská služba"),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.CreateVersion7() });
            }
        }

        if (await db.Organizations.AnyAsync(cancellationToken))
        {
            return;
        }

        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.AdminEmail))
        {
            LogMissingAdmin(logger);
            return;
        }

        var now = timeProvider.GetUtcNow();
        var organization = Organization.Create(settings.OrganizationName, now);
        Person admin = null!;

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            db.Organizations.Add(organization);
            tenant.Use(organization.Id);

            foreach (var (code, name) in DefaultServiceTypes)
            {
                db.ServiceTypes.Add(ServiceType.Create(code, name, null));
            }

            admin = Person.Create(settings.AdminFirstName, settings.AdminLastName, settings.AdminEmail, MembershipStatus.Member, null, now);
            admin.GrantAccess(now);
            db.People.Add(admin);
            db.AuditLog.Add(AuditLogEntry.Create(AuditAction.BootstrapAdminCreated, null, admin.Id, null, now));
            await db.SaveChangesAsync(ct);

            await accounts.EnsureAccountAsync(admin, ct);
            await accounts.AddToRoleAsync(admin.Id, Roles.Admin, ct);
            await accounts.AddToRoleAsync(admin.Id, Roles.Leader, ct);

            if (environment.IsDevelopment() && !string.IsNullOrEmpty(settings.DevelopmentPassword))
            {
                await SetDevelopmentPasswordAsync(admin.Id, settings.DevelopmentPassword);
                if (settings.DevelopmentDemoData)
                {
                    await DemoDataSeeder.SeedAsync(db, accounts, userManager, settings.DevelopmentPassword, now, ct);
                }
            }
        }, cancellationToken);

        LogBootstrapped(logger, organization.Id, admin.Id);

        if (settings.SendInvitation && string.IsNullOrEmpty(settings.DevelopmentPassword))
        {
            await accounts.SendInvitationAsync(admin.Id, cancellationToken);
        }
    }

    private async Task SetDevelopmentPasswordAsync(Guid personId, string password)
    {
        var user = await userManager.Users.FirstAsync(u => u.PersonId == personId);
        await userManager.AddPasswordAsync(user, password);
        user.EmailConfirmed = true;
        await userManager.UpdateAsync(user);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bootstrap skipped: Bootstrap:AdminEmail is not configured")]
    private static partial void LogMissingAdmin(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bootstrap created organization {OrganizationId} with admin person {PersonId}")]
    private static partial void LogBootstrapped(ILogger logger, Guid organizationId, Guid personId);
}
