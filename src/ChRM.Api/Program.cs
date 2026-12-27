using ChRM.Api;
using ChRM.Api.Infrastructure;
using ChRM.Application;
using ChRM.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Ukázka: Clean Architecture composition root – každá vrstva registruje své služby.
builder.Services
    .AddSingleton(TimeProvider.System)
    .AddApplication(builder.Configuration)
    .AddInfrastructure(builder.Configuration)
    .AddPresentation(builder.Configuration, builder.Environment);

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseSecurityHeaders();
app.UseRequestLocalization();

// Ukázka: OpenAPI + Swagger UI jen ve vývoji – v produkci se struktura API nezveřejňuje.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "ChRM API"));
}

// Build Reactu (wwwroot) – statické soubory bez dat, takže smí být bez přihlášení.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<ViewAsMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

// Neznámé /api/* → 404 (resp. 401 bez přihlášení), ostatní cesty patří React routeru.
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html").AllowAnonymous();

await app.Services.InitializeDatabaseAsync(app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"));

await app.RunAsync();

/// <summary>Vstupní bod – veřejný kvůli WebApplicationFactory v integračních testech.</summary>
public partial class Program;
