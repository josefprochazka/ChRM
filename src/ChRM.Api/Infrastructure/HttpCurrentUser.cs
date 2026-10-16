using System.Security.Claims;
using ChRM.Application.Abstractions;
using ChRM.Infrastructure.Identity;

namespace ChRM.Api.Infrastructure;

/// <summary>Přihlášený uživatel z claimů cookie. Bez obou Id (osoba, organizace) není považován za přihlášeného.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated =>
        Principal?.Identity?.IsAuthenticated == true && TryGetGuid(ChrmClaimTypes.PersonId, out _) && TryGetGuid(ChrmClaimTypes.OrganizationId, out _);

    public Guid PersonId => GetGuid(ChrmClaimTypes.PersonId);

    public Guid OrganizationId => GetGuid(ChrmClaimTypes.OrganizationId);

    public IReadOnlyCollection<string> Roles =>
        Principal?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray() ?? [];

    private Guid GetGuid(string claimType) =>
        TryGetGuid(claimType, out var value) ? value : throw new UnauthorizedAccessException();

    private bool TryGetGuid(string claimType, out Guid value) =>
        Guid.TryParse(Principal?.FindFirstValue(claimType), out value);
}
