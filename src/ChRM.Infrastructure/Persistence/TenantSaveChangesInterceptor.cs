using ChRM.Domain.Common;
using ChRM.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ChRM.Infrastructure.Persistence;

/// <summary>
/// Pojistka k filtru dotazů: při uložení doplní OrganizationId novým záznamům
/// a odmítne jakýkoliv zápis do dat jiné organizace.
/// </summary>
// Ukázka: EF Core SaveChangesInterceptor – průřezová logika na jednom místě, služby na tenanty nemyslí.
internal sealed class TenantSaveChangesInterceptor(ITenantContext tenant) : SaveChangesInterceptor
{
    private const string OrganizationIdProperty = nameof(IOrganizationScoped.OrganizationId);

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            Apply(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            Apply(eventData.Context);
        }

        return base.SavingChanges(eventData, result);
    }

    private void Apply(DbContext context)
    {
        foreach (var entry in context.ChangeTracker.Entries<IOrganizationScoped>())
        {
            var property = entry.Property(OrganizationIdProperty);
            switch (entry.State)
            {
                case EntityState.Added:
                    var organizationId = tenant.OrganizationId
                        ?? throw new InvalidOperationException("Nelze uložit data bez určené organizace.");
                    if ((Guid)property.CurrentValue! == Guid.Empty)
                    {
                        property.CurrentValue = organizationId;
                    }
                    else if ((Guid)property.CurrentValue! != organizationId)
                    {
                        throw new InvalidOperationException("Pokus o zápis do dat jiné organizace.");
                    }

                    break;

                case EntityState.Modified or EntityState.Deleted:
                    if (tenant.OrganizationId is null
                        || (Guid)property.OriginalValue! != tenant.OrganizationId
                        || property.IsModified)
                    {
                        throw new InvalidOperationException("Pokus o změnu dat jiné organizace.");
                    }

                    break;

                default:
                    break;
            }
        }
    }
}
