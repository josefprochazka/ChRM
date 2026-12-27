using System.Globalization;
using System.Security.Claims;
using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ChRM.Infrastructure.Identity;

/// <summary>
/// Správce se podívá do appky očima jiného člověka – jen pro čtení. Žádné přihlášení za něj se nedělá: správce dostane
/// lístek na dvě hodiny a server při každém požadavku znovu ověří, že je pořád správcem a že člověk má pořád přístup.
/// </summary>
public interface IViewAsService
{
    /// <summary>Vydá lístek a zapíše to do auditu.</summary>
    Task<string> StartAsync(Guid personId, CancellationToken cancellationToken);

    /// <summary>Totožnost člověka, na kterého se správce dívá; null = lístek neplatí.</summary>
    Task<ClaimsPrincipal?> ResolveAsync(ClaimsPrincipal admin, string ticket, CancellationToken cancellationToken);

    /// <summary>Zapíše, že tu člověk byl (nejvýš jednou za pár minut).</summary>
    Task TouchAsync(ClaimsPrincipal user, CancellationToken cancellationToken);
}

internal sealed class ViewAsService(
    ChrmDbContext db,
    ICurrentUser currentUser,
    IAuditLog auditLog,
    IAppClock clock,
    IMemoryCache cache,
    IDataProtectionProvider dataProtection) : IViewAsService
{
    private static readonly TimeSpan TicketLifetime = TimeSpan.FromHours(2);
    private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(5);

    private readonly ITimeLimitedDataProtector _protector = dataProtection.CreateProtector("ChRM.ViewAs.v1").ToTimeLimitedDataProtector();

    public async Task<string> StartAsync(Guid personId, CancellationToken cancellationToken)
    {
        if (!currentUser.IsAdmin() || currentUser.IsViewAs)
        {
            throw new ForbiddenAccessException();
        }

        if (!await db.People.AnyAsync(p => p.Id == personId && p.HasAccess && p.UserId != null && p.ArchivedAt == null, cancellationToken))
        {
            throw new NotFoundException(L.T("Člověk s účtem", "Person with an account"), personId);
        }

        auditLog.Add(AuditLogEntry.Create(AuditAction.ViewedAs, currentUser.PersonId, personId, null, clock.Now));
        await db.SaveChangesAsync(cancellationToken);
        return _protector.Protect($"{currentUser.UserId}|{currentUser.OrganizationId}|{personId}", TicketLifetime);
    }

    public async Task<ClaimsPrincipal?> ResolveAsync(ClaimsPrincipal admin, string ticket, CancellationToken cancellationToken)
    {
        string[] parts;
        try
        {
            parts = _protector.Unprotect(ticket).Split('|');
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }

        // Lístek platí jen tomu správci, kterému byl vydaný, a jen v tom kostele.
        if (admin.FindFirstValue(ClaimTypes.NameIdentifier) != parts[0]
            || admin.FindFirstValue(ChrmClaimTypes.OrganizationId) != parts[1]
            || !admin.HasClaim(ChrmClaimTypes.ChurchRole, Roles.Admin))
        {
            return null;
        }

        var membership = await ChrmClaimsPrincipalFactory.FindPersonAsync(
            db, Guid.Parse(parts[2], CultureInfo.InvariantCulture), Guid.Parse(parts[1], CultureInfo.InvariantCulture), cancellationToken);
        if (membership is not { UserId: { } userId })
        {
            return null;
        }

        var identity = new ClaimsIdentity("ViewAs");
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, userId.ToString("D", CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim(ChrmClaimTypes.ViewAs, "1"));
        ChrmClaimsPrincipalFactory.AddChurchClaims(identity, membership);
        return new ClaimsPrincipal(identity);
    }

    public async Task TouchAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(user.FindFirstValue(ChrmClaimTypes.PersonId), out var personId) || cache.TryGetValue(("seen", personId), out _))
        {
            return;
        }

        cache.Set(("seen", personId), true, TouchInterval);
        var now = clock.Now;

        // Přímý UPDATE – nesmí zvednout verzi osoby, jinak by správci padalo ukládání jejích údajů.
        await db.People.Where(p => p.Id == personId).ExecuteUpdateAsync(s => s.SetProperty(p => p.LastSeenAt, now), cancellationToken);
    }
}
