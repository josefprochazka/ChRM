using ChRM.Domain.Access;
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

    /// <summary>
    /// E-mail správce platformy – mimo zdrojový kód (user-secrets, .env). Jakmile se s ním někdo zaregistruje
    /// (nebo přihlásí přes Google), dostane roli správce platformy.
    /// </summary>
    public string? PlatformAdminEmail { get; set; }

    /// <summary>Jen pro lokální vývoj: účet správce s heslem rovnou + ukázkový kostel. V produkci se ignoruje.</summary>
    public string? DevelopmentPassword { get; set; }

    public bool DevelopmentDemoData { get; set; }
}

/// <summary>
/// Při startu zajistí roli správce platformy a jeho účet; ve vývoji navíc ukázkový kostel.
/// Idempotentní – opakované spuštění nic nezdvojí.
/// </summary>
internal sealed partial class BootstrapSeeder(
    ChrmDbContext db,
    TenantContext tenant,
    RoleManager<IdentityRole<Guid>> roleManager,
    UserManager<AppUser> userManager,
    TimeProvider timeProvider,
    IHostEnvironment environment,
    IOptions<BootstrapOptions> options,
    ILogger<BootstrapSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (!await roleManager.RoleExistsAsync(PlatformRoles.Admin))
        {
            await roleManager.CreateAsync(new IdentityRole<Guid>(PlatformRoles.Admin) { Id = Guid.CreateVersion7() });
        }

        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.PlatformAdminEmail))
        {
            LogMissingAdmin(logger);
            return;
        }

        var developmentPassword = environment.IsDevelopment() ? settings.DevelopmentPassword : null;
        var admin = await userManager.FindByEmailAsync(settings.PlatformAdminEmail);
        if (admin is null && !string.IsNullOrEmpty(developmentPassword))
        {
            admin = new AppUser
            {
                Id = Guid.CreateVersion7(),
                UserName = settings.PlatformAdminEmail,
                Email = settings.PlatformAdminEmail,
                EmailConfirmed = true,
                FirstName = "Adam",
                LastName = "Kovář",
                LockoutEnabled = true,
                CreatedAt = timeProvider.GetUtcNow(),
            };
            await userManager.CreateAsync(admin, developmentPassword);
        }

        if (admin is not null && !await userManager.IsInRoleAsync(admin, PlatformRoles.Admin))
        {
            await userManager.AddToRoleAsync(admin, PlatformRoles.Admin);
            LogPlatformAdmin(logger, admin.Id);
        }

        if (admin is not null && !string.IsNullOrEmpty(developmentPassword) && settings.DevelopmentDemoData
            && !await db.Organizations.AnyAsync(cancellationToken))
        {
            await DemoDataSeeder.SeedAsync(db, tenant, userManager, admin, developmentPassword, timeProvider.GetUtcNow(), cancellationToken);
            LogDemo(logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Bootstrap: Bootstrap:PlatformAdminEmail is not configured")]
    private static partial void LogMissingAdmin(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bootstrap: account {UserId} is platform admin")]
    private static partial void LogPlatformAdmin(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bootstrap: demo church created")]
    private static partial void LogDemo(ILogger logger);
}
