using ChRM.Application.Abstractions;

namespace ChRM.Infrastructure.Tenancy;

/// <summary>Aktuální organizace pro filtr dotazů. Null = žádná → dotazy nevrátí nic.</summary>
public interface ITenantContext
{
    Guid? OrganizationId { get; }
}

/// <summary>
/// Organizace se bere z přihlášeného uživatele. Mimo HTTP požadavek (seed, přihlašování,
/// kdy ještě nikdo přihlášený není) ji lze výslovně nastavit přes <see cref="Use"/>.
/// </summary>
public sealed class TenantContext(ICurrentUser currentUser) : ITenantContext
{
    private Guid? _override;

    public Guid? OrganizationId => _override ?? (currentUser.IsAuthenticated ? currentUser.OrganizationId : null);

    public void Use(Guid organizationId) => _override = organizationId;
}
