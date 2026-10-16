using ChRM.Application.Abstractions;
using ChRM.Infrastructure.Email;
using ChRM.Infrastructure.Identity;
using ChRM.Infrastructure.Import;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Persistence.Repositories;
using ChRM.Infrastructure.Seeding;
using ChRM.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ChRM.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<TenantSaveChangesInterceptor>();

        var connectionString = configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Chybí connection string 'Database'.");

        // Ukázka: EF Core + SQL Server s automatickým opakováním při přechodných chybách (doporučeno pro Azure SQL).
        services.AddDbContext<ChrmDbContext>((sp, options) => options
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
            .AddInterceptors(sp.GetRequiredService<TenantSaveChangesInterceptor>()));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPersonRepository, PersonRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IAttendanceRepository, AttendanceRepository>();
        services.AddScoped<IServiceTypeRepository, ServiceTypeRepository>();
        services.AddScoped<INoteRepository, NoteRepository>();
        services.AddScoped<ICareAssignmentRepository, CareAssignmentRepository>();
        services.AddScoped<IAuditLog, AuditLogRepository>();
        services.AddSingleton<IPeopleCsvReader, CsvPeopleReader>();

        services.AddChrmIdentity();
        services.AddEmail(configuration);

        services.Configure<BootstrapOptions>(configuration.GetSection(BootstrapOptions.SectionName));
        services.AddScoped<BootstrapSeeder>();

        return services;
    }

    public static async Task InitializeDatabaseAsync(this IServiceProvider services, bool applyMigrations, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        if (applyMigrations)
        {
            await scope.ServiceProvider.GetRequiredService<ChrmDbContext>().Database.MigrateAsync(cancellationToken);
        }

        await scope.ServiceProvider.GetRequiredService<BootstrapSeeder>().SeedAsync(cancellationToken);
    }

    // Ukázka: ASP.NET Core Identity – role, hashovaná hesla, politika hesel, lockout, tokeny pro pozvánku a reset.
    private static void AddChrmIdentity(this IServiceCollection services)
    {
        services
            .AddIdentity<AppUser, IdentityRole<Guid>>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true;

                options.Password.RequiredLength = 12;
                options.Password.RequiredUniqueChars = 5;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                options.Tokens.ProviderMap[InvitationTokenProvider.ProviderName] =
                    new TokenProviderDescriptor(typeof(InvitationTokenProvider));
            })
            .AddEntityFrameworkStores<ChrmDbContext>()
            .AddSignInManager<ChrmSignInManager>()
            .AddClaimsPrincipalFactory<ChrmClaimsPrincipalFactory>()
            .AddErrorDescriber<CzechIdentityErrorDescriber>()
            .AddDefaultTokenProviders();

        services.AddTransient<InvitationTokenProvider>();
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));

        // Ověření cookie při každém požadavku → odebraný přístup nebo role platí okamžitě.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<ISignInService, SignInService>();
    }

    private static void AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(EmailOptions.SectionName);
        services.Configure<EmailOptions>(section);

        switch (section.GetValue<string>(nameof(EmailOptions.Provider)))
        {
            case "Smtp":
                services.AddScoped<IEmailSender, SmtpEmailSender>();
                break;
            case "Acs":
                services.AddSingleton<IEmailSender, AcsEmailSender>();
                break;
            default:
                services.AddSingleton<IEmailSender, NullEmailSender>();
                break;
        }
    }
}
