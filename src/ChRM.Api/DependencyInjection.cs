using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using ChRM.Api.Authorization;
using ChRM.Api.Infrastructure;
using ChRM.Application.Abstractions;
using ChRM.Infrastructure.Identity;
using ChRM.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using OpenTelemetry.Instrumentation.AspNetCore;

namespace ChRM.Api;

public static class DependencyInjection
{
    public const string AuthRateLimitPolicy = "auth";

    /// <summary>Přihlášený účet – i bez kostela (onboarding, nastavení účtu, vstup do kostela).</summary>
    public const string SignedInPolicy = "signed-in";

    public const string PlatformAdminPolicy = "platform-admin";
    public const string AntiforgeryHeader = "X-XSRF-TOKEN";

    public static IServiceCollection AddPresentation(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services
            .AddControllers(options => options.Filters.Add<AntiforgeryFilter>())
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddValidatorsFromAssemblyContaining<GlobalExceptionHandler>(includeInternalTypes: true);
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();

        // Mimo vývoj jen přes HTTPS. Lokálně (docker compose na http://localhost) podle požadavku.
        var cookieSecurity = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

        services.AddAntiforgery(options =>
        {
            options.HeaderName = AntiforgeryHeader;
            options.Cookie.Name = "chrm.af";
            options.Cookie.SecurePolicy = cookieSecurity;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

        services.AddChrmAuthentication(configuration, cookieSecurity);
        services.AddChrmAuthorization();
        services.AddRateLimiting(configuration);

        // Jazyk odpovědí (hlášky chyb) podle hlavičky Accept-Language – frontend ji posílá podle přepínače CZ/EN.
        services.Configure<RequestLocalizationOptions>(options =>
        {
            string[] cultures = ["cs", "en"];
            options.SetDefaultCulture("cs").AddSupportedCultures(cultures).AddSupportedUICultures(cultures);
            options.RequestCultureProviders = [new Microsoft.AspNetCore.Localization.AcceptLanguageHeaderRequestCultureProvider()];
        });

        services.AddOpenApi();
        services.AddHealthChecks().AddDbContextCheck<ChrmDbContext>();

        // Klíče pro šifrování cookie a tokenů – musí přežít restart, jinak se všichni odhlásí a pozvánky přestanou platit.
        var dataProtection = services.AddDataProtection().SetApplicationName("ChRM");
        var keysPath = configuration["DataProtection:KeysPath"];
        if (!string.IsNullOrEmpty(keysPath))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }

        // Za reverzní proxy (Azure App Service, Docker) – aby aplikace věděla, že požadavek přišel přes HTTPS.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddTelemetry(configuration);

        return services;
    }

    // Ukázka: cookie autentizace pro SPA na stejné doméně – HttpOnly cookie, žádný token v JavaScriptu.
    private static void AddChrmAuthentication(this IServiceCollection services, IConfiguration configuration, CookieSecurePolicy cookieSecurity)
    {
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "chrm.auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = cookieSecurity;
            options.Cookie.SameSite = SameSiteMode.Lax; // Lax kvůli návratu z Google OAuth (top-level redirect).
            options.ExpireTimeSpan = TimeSpan.FromHours(12);
            options.SlidingExpiration = true;

            // API nepřesměrovává na login stránku – vrací 401/403 a SPA si poradí.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        services.ConfigureExternalCookie(options =>
        {
            options.Cookie.SecurePolicy = cookieSecurity;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
        });

        var googleClientId = configuration["Authentication:Google:ClientId"];
        if (string.IsNullOrEmpty(googleClientId))
        {
            return; // Bez Google přihlášení (lokálně) funguje e-mail + heslo.
        }

        services.AddAuthentication().AddGoogle(options =>
        {
            options.ClientId = googleClientId;
            options.ClientSecret = configuration["Authentication:Google:ClientSecret"]
                ?? throw new InvalidOperationException("Chybí Authentication:Google:ClientSecret.");
            options.SignInScheme = Microsoft.AspNetCore.Identity.IdentityConstants.ExternalScheme;
            options.CallbackPath = "/signin-google";

            // Google vrací příznak ověřeného e-mailu – bez něj přihlášení odmítneme.
            options.ClaimActions.MapCustomJson(ChrmClaimTypes.EmailVerified, json =>
                json.TryGetProperty("email_verified", out var verified) ? verified.ToString()
                : json.TryGetProperty("verified_email", out var legacy) ? legacy.ToString()
                : null);
        });
    }

    private static void AddChrmAuthorization(this IServiceCollection services)
    {
        // Ukázka: secure by default – FallbackPolicy zamkne každý endpoint bez [AllowAnonymous],
        // takže zapomenutý endpoint nikdy není veřejný (a vyžaduje otevřený kostel).
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim(ChrmClaimTypes.PersonId)
                .RequireClaim(ChrmClaimTypes.OrganizationId)
                .Build())
            .AddPolicy(SignedInPolicy, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(PlatformAdminPolicy, policy => policy.RequireAuthenticatedUser().RequireRole(ChRM.Domain.Access.PlatformRoles.Admin));

        services.AddSingleton<IAuthorizationPolicyProvider, ChrmPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
        services.AddScoped<IAuthorizationHandler, ServiceHandler>();
    }

    // Ukázka: vestavěný rate limiting – ochrana přihlášení proti hádání hesel.
    private static void AddRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var permitLimit = configuration.GetValue("RateLimiting:AuthPermitLimit", 10);
        var window = TimeSpan.FromSeconds(configuration.GetValue("RateLimiting:AuthWindowSeconds", 60));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthRateLimitPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window }));
        });
    }

    // Ukázka: OpenTelemetry → Azure Application Insights, bez osobních údajů v telemetrii.
    private static void AddTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrEmpty(configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
        {
            return;
        }

        services.AddOpenTelemetry().UseAzureMonitor();

        // Query string může obsahovat hledané jméno → do telemetrie neposíláme.
        services.Configure<AspNetCoreTraceInstrumentationOptions>(options =>
            options.EnrichWithHttpRequest = (activity, _) => activity.SetTag("url.query", null));
    }
}
