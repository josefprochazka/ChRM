using System.Collections.Concurrent;
using ChRM.Application.Abstractions;
using ChRM.Domain.People;
using ChRM.Infrastructure.Identity;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.MsSql;

namespace ChRM.IntegrationTests.Infrastructure;

/// <summary>
/// Ukázka: integrační testy přes WebApplicationFactory + Testcontainers – skutečné API, skutečný
/// SQL Server v Dockeru, skutečné přihlášení (cookie + antiforgery). Jen e-maily jdou do paměti.
/// </summary>
public sealed class ChrmApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Test-heslo-123";

    private readonly MsSqlContainer _database = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU21-ubuntu-22.04").Build();

    public FakeEmailSender Emails { get; } = new();

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        _ = Server; // spustí host → migrace + seed (admin a demo data)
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
        builder.UseSetting("Bootstrap:AdminEmail", "admin@chrm.local");
        builder.UseSetting("Bootstrap:DevelopmentPassword", Password);
        builder.UseSetting("Bootstrap:DevelopmentDemoData", "true");
        builder.UseSetting("RateLimiting:AuthPermitLimit", "10000");
        builder.UseSetting("Authentication:Google:ClientId", "");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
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

    /// <summary>Organizace ze seedu (testy izolace zakládají další, proto podle admina).</summary>
    public Task<Guid> GetOrganizationIdAsync() =>
        WithDbAsync(null, (db, _) => db.People
            .IgnoreQueryFilters()
            .Where(p => p.NormalizedEmail == "ADMIN@CHRM.LOCAL")
            .Select(p => p.OrganizationId)
            .SingleAsync());

    /// <summary>Založí člověka s přístupem a heslem (bez API, aby testy nezávisely jeden na druhém).</summary>
    public async Task<(Guid PersonId, string Email)> CreateUserAsync(string firstName, params string[] roles)
    {
        var organizationId = await GetOrganizationIdAsync();
        var email = $"{firstName.ToLowerInvariant()}-{Guid.NewGuid():N}@chrm.local";

        var personId = await WithDbAsync(organizationId, async (db, services) =>
        {
            var person = Person.Create(firstName, "Testovací", email, MembershipStatus.Member, null, DateTimeOffset.UtcNow);
            person.GrantAccess(DateTimeOffset.UtcNow);
            db.People.Add(person);
            await db.SaveChangesAsync();

            var accounts = services.GetRequiredService<IAccountService>();
            await accounts.EnsureAccountAsync(person, CancellationToken.None);
            foreach (var role in roles)
            {
                await accounts.AddToRoleAsync(person.Id, role, CancellationToken.None);
            }

            var userManager = services.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.Users.SingleAsync(u => u.PersonId == person.Id);
            await userManager.AddPasswordAsync(user, Password);
            user.EmailConfirmed = true;
            await userManager.UpdateAsync(user);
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
