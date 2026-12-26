using System.Security.Claims;
using ChRM.Application.Abstractions;
using ChRM.Domain.Access;
using ChRM.Infrastructure.Identity;

namespace ChRM.Api.Infrastructure;

/// <summary>Přihlášený uživatel z claimů cookie. „V kostele“ je jen s oběma Id (osoba, organizace).</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsSignedIn => Principal?.Identity?.IsAuthenticated == true && TryGetGuid(ClaimTypes.NameIdentifier, out _);

    public bool IsAuthenticated =>
        IsSignedIn && TryGetGuid(ChrmClaimTypes.PersonId, out _) && TryGetGuid(ChrmClaimTypes.OrganizationId, out _);

    public Guid UserId => GetGuid(ClaimTypes.NameIdentifier);

    public Guid PersonId => GetGuid(ChrmClaimTypes.PersonId);

    public Guid OrganizationId => GetGuid(ChrmClaimTypes.OrganizationId);

    public IReadOnlyCollection<string> Roles =>
        Principal?.FindAll(ChrmClaimTypes.ChurchRole).Select(c => c.Value).ToArray() ?? [];

    public IReadOnlyCollection<string> Modules =>
        Principal?.FindAll(ChrmClaimTypes.ChurchModule).Select(c => c.Value).ToArray() ?? [];

    public IReadOnlySet<string> Permissions =>
        Principal?.FindAll(ChrmClaimTypes.ChurchPermission).Select(c => c.Value).ToHashSet(StringComparer.Ordinal) ?? [];

    public bool IsPlatformAdmin => Principal?.IsInRole(PlatformRoles.Admin) == true;

    private Guid GetGuid(string claimType) =>
        TryGetGuid(claimType, out var value) ? value : throw new UnauthorizedAccessException();

    private bool TryGetGuid(string claimType, out Guid value) =>
        Guid.TryParse(Principal?.FindFirstValue(claimType), out value);
}
