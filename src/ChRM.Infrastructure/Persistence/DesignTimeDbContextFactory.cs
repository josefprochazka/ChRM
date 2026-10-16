using ChRM.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ChRM.Infrastructure.Persistence;

/// <summary>Pro `dotnet ef migrations` – model se sestaví bez běžící aplikace a bez přihlášeného uživatele.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ChrmDbContext>
{
    public ChrmDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ChrmDbContext>()
            .UseSqlServer("Server=localhost;Database=ChRM;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new ChrmDbContext(options, new NoTenant());
    }

    private sealed class NoTenant : ITenantContext
    {
        public Guid? OrganizationId => null;
    }
}
