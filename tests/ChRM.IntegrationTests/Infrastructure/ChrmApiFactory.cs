using System.Collections.Concurrent;
using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Bible;
using ChRM.Domain.People;
using ChRM.Infrastructure.Identity;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Push;
using ChRM.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ChRM.Domain.Access;
using Testcontainers.MySql;

namespace ChRM.IntegrationTests.Infrastructure;

/// <summary>
/// Ukázka: integrační testy přes WebApplicationFactory + Testcontainers – skutečné API, skutečný
/// MySQL 8 v Dockeru (nastavený jako produkční server – utf8mb4 + česká kolace), skutečné přihlášení (cookie + antiforgery). Jen e-maily jdou do paměti.
/// </summary>
public sealed class ChrmApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Test-heslo-123";

    private readonly MySqlContainer _database = new MySqlBuilder("mysql:8.0")
        .WithCommand("--character-set-server=utf8mb4", "--collation-server=utf8mb4_cs_0900_ai_ci")
        .Build();

    public FakeEmailSender Emails { get; } = new();

    public FakeAi Ai { get; } = new();

    public FakePush Push { get; } = new();

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        _ = Server; // spustí host → migrace + seed (admin a demo data)

        // Ukázkový vedoucí je v testech starší v kostele, kde správce starším povolil i plánování, detaily a skupinky.
        await WithDbAsync(await GetOrganizationIdAsync(), async (db, _) =>
        {
            var church = await db.Organizations.SingleAsync(o => o.Name == "Kostel Ukázka");
            church.SetRolePermissions(Roles.Elder, PermissionRules.Complete([
                .. RolePermissions.ForRole(Roles.Elder),
                Permissions.PeopleDetails, Permissions.GroupsLead, Permissions.NotesReadAll, Permissions.CareManage, Permissions.ScheduleEdit,
            ]));
            return await db.SaveChangesAsync();
        });
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development kvůli demo datům s heslem (Bootstrap:DevelopmentPassword) – v produkci se ignorují.
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Database", _database.GetConnectionString());
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "true");
        builder.UseSetting("Bootstrap:PlatformAdminEmail", "admin@chrm.local");
        builder.UseSetting("Bootstrap:DevelopmentPassword", Password);
        builder.UseSetting("Bootstrap:DevelopmentDemoData", "true");
        builder.UseSetting("RateLimiting:AuthPermitLimit", "10000");
        builder.UseSetting("Push:Delay", "00:00:00.5");
        builder.UseSetting("Authentication:Google:ClientId", "");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            services.RemoveAll<IBibleTextSource>();
            services.AddSingleton<IBibleTextSource, FakeBibleText>();
            services.RemoveAll<IAiCommentator>();
            services.AddSingleton<IAiCommentator>(Ai);
            services.RemoveAll<IPushTransport>();
            services.AddSingleton<IPushTransport>(Push);
        });
    }

    /// <summary>Klient s vlastními cookies (= jeden prohlížeč).</summary>
    public ApiClient CreateApiClient() =>
        new(CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true }));

    public async Task<ApiClient> LoginAsAsync(string email, string password = Password)
    {
        var client = CreateApiClient();
        await client.LoginAsync(email, password);
        return client;
    }

    /// <summary>Spustí kód nad DbContextem v kontextu dané organizace (pro přípravu dat).</summary>
    public async Task<T> WithDbAsync<T>(Guid? organizationId, Func<ChrmDbContext, IServiceProvider, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        if (organizationId is { } id)
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(id);
        }

        return await action(scope.ServiceProvider.GetRequiredService<ChrmDbContext>(), scope.ServiceProvider);
    }

    /// <summary>Ukázkový kostel ze seedu (testy zakládají další, proto podle názvu).</summary>
    public Task<Guid> GetOrganizationIdAsync() =>
        WithDbAsync(null, (db, _) => db.Organizations
            .Where(o => o.Name == "Kostel Ukázka")
            .Select(o => o.Id)
            .SingleAsync());

    /// <summary>Účet s potvrzeným e-mailem a heslem, zatím bez kostela.</summary>
    public async Task<(Guid UserId, string Email)> CreateAccountAsync(string firstName)
    {
        var email = $"{firstName.ToLowerInvariant()}-{Guid.NewGuid():N}@chrm.local";
        await using var scope = Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = "Testovací",
            LockoutEnabled = true,
        };
        var result = await userManager.CreateAsync(user, Password);
        Assert.True(result.Succeeded);
        return (user.Id, email);
    }

    /// <summary>Založí člověka v ukázkovém kostele s účtem a heslem (bez API, aby testy nezávisely jeden na druhém).</summary>
    public async Task<(Guid PersonId, string Email)> CreateUserAsync(string firstName, params string[] roles)
    {
        var organizationId = await GetOrganizationIdAsync();
        var (userId, email) = await CreateAccountAsync(firstName);

        var personId = await WithDbAsync(organizationId, async (db, _) =>
        {
            var now = DateTimeOffset.UtcNow;
            var person = Person.Create(firstName, "Testovací", email, MembershipStatus.Member, null, now);
            person.LinkUser(userId, now);
            person.GrantAccess(now);
            person.SetRoles(roles.Length == 0 ? [Roles.Member] : roles.Intersect(Roles.Stored), now);
            db.People.Add(person);
            foreach (var code in roles.Select(Roles.ServiceCodeOf).OfType<string>())
            {
                person.AssignService(await db.ServiceTypes.SingleAsync(s => s.Code == code), DateOnly.FromDateTime(now.UtcDateTime), person.Id);
            }

            await db.SaveChangesAsync();
            return person.Id;
        });

        return (personId, email);
    }
}

public sealed class FakeEmailSender : IEmailSender
{
    public ConcurrentBag<EmailMessage> Sent { get; } = [];

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        Sent.Add(message);
        return Task.CompletedTask;
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ChrmApiFactory>
{
    public const string Name = "api";
}
