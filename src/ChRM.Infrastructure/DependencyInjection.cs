using ChRM.Application.Abstractions;
using ChRM.Application.Bible;
using ChRM.Application.Churches;
using ChRM.Application.Elders;
using ChRM.Application.Chat;
using ChRM.Application.Platform;
using ChRM.Application.Profile;
using ChRM.Application.Push;
using ChRM.Infrastructure.Bible;
using ChRM.Infrastructure.Email;
using ChRM.Infrastructure.Identity;
using ChRM.Infrastructure.Import;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Persistence.Repositories;
using ChRM.Infrastructure.Push;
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

        // Spojení vždy v utf8mb4 (čeština, emoji) – nezávisle na tom, co je v connection stringu.
        var connectionString = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(
            configuration.GetConnectionString("Database")
                ?? throw new InvalidOperationException("Chybí connection string 'Database'."))
        {
            CharacterSet = "utf8mb4",
        }.ConnectionString;

        // Ukázka: EF Core + MySQL 8 (oficiální provider MySql.EntityFrameworkCore) s opakováním při přechodných chybách.
        services.AddDbContext<ChrmDbContext>((sp, options) => options
            .UseMySQL(connectionString, mysql => mysql.EnableRetryOnFailure())
            .AddInterceptors(sp.GetRequiredService<TenantSaveChangesInterceptor>()));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPersonRepository, PersonRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IAttendanceRepository, AttendanceRepository>();
        services.AddScoped<IServiceTypeRepository, ServiceTypeRepository>();
        services.AddScoped<INoteRepository, NoteRepository>();
        services.AddScoped<IElderNoteRepository, ElderNoteRepository>();
        services.AddScoped<IElderBoardRepository, ElderBoardRepository>();
        services.AddScoped<IChatRepository, ChatRepository>();
        services.AddScoped<Application.Songs.ISongRepository, SongRepository>();
        services.AddScoped<Application.Bands.IBandRepository, BandRepository>();
        services.AddScoped<Application.Bands.IBandRotationRepository, BandRotationRepository>();
        services.AddScoped<ICareAssignmentRepository, CareAssignmentRepository>();
        services.AddScoped<IAuditLog, AuditLogRepository>();
        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<IJoinRequestRepository, JoinRequestRepository>();
        services.AddScoped<IRoleRequestRepository, RoleRequestRepository>();
        services.AddScoped<IScheduleRepository, ScheduleRepository>();
        services.AddScoped<ICalendarFeed, CalendarFeed>();
        services.AddSingleton<IPeopleCsvReader, CsvPeopleReader>();
        services.AddSingleton<ITableReader, TableReader>();

        services.AddMemoryCache();
        services.AddScoped<IBibleRepository, BibleRepository>();
        services.AddHttpClient<IBibleTextSource, HelloAoBibleText>(client =>
        {
            client.BaseAddress = new Uri("https://bible.helloao.org/api/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddHttpClient<IAiCommentator, AiCommentator>(client =>
        {
            client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
        });

        services.Configure<PushOptions>(configuration.GetSection("Push"));
        services.AddScoped<PushKeys>();
        services.AddScoped<IPushSubscriptions, PushSubscriptions>();
        services.AddHttpClient<IPushTransport, WebPushTransport>(client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddSingleton<ChatPushSender>();
        services.AddSingleton<IChatNotifier>(sp => sp.GetRequiredService<ChatPushSender>());
        services.AddHostedService(sp => sp.GetRequiredService<ChatPushSender>());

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
            var db = scope.ServiceProvider.GetRequiredService<ChrmDbContext>();
            await db.Database.MigrateAsync(cancellationToken);
            await CollationReconciler.ReconcileAsync(db, cancellationToken);
        }

        await scope.ServiceProvider.GetRequiredService<BootstrapSeeder>().SeedAsync(cancellationToken);
    }

    // Ukázka: ASP.NET Core Identity – hashovaná hesla, politika hesel, lockout, potvrzení e-mailu, reset hesla.
    private static void AddChrmIdentity(this IServiceCollection services)
    {
        services
            .AddIdentity<AppUser, IdentityRole<Guid>>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true;

                // Délka je víc než složitost (NIST): stačí 10 znaků, bez povinných speciálních znaků.
                options.Password.RequiredLength = 10;
                options.Password.RequiredUniqueChars = 4;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                options.Tokens.ProviderMap[EmailConfirmationTokenProvider.ProviderName] =
                    new TokenProviderDescriptor(typeof(EmailConfirmationTokenProvider));
                options.Tokens.EmailConfirmationTokenProvider = EmailConfirmationTokenProvider.ProviderName;
            })
            .AddEntityFrameworkStores<ChrmDbContext>()
            .AddClaimsPrincipalFactory<ChrmClaimsPrincipalFactory>()
            .AddErrorDescriber<ChrmIdentityErrorDescriber>()
            .AddDefaultTokenProviders();

        services.AddTransient<EmailConfirmationTokenProvider>();
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));

        // Ověření cookie při každém požadavku → odebraný přístup nebo role platí okamžitě.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<ISignInService, SignInService>();
        services.AddScoped<IChurchDirectory, ChurchDirectory>();
        services.AddScoped<AccountProfileService>();
        services.AddScoped<IAccountProfileService>(sp => sp.GetRequiredService<AccountProfileService>());
        services.AddScoped<IAiKeyStore>(sp => sp.GetRequiredService<AccountProfileService>());
        services.AddScoped<IPlatformAdminService, PlatformAdminService>();
        services.AddScoped<IViewAsService, ViewAsService>();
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
