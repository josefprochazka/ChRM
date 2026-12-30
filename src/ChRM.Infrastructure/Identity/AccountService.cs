using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Domain.Access;
using ChRM.Domain.People;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ChRM.Infrastructure.Identity;

internal sealed partial class AccountService(
    ChrmDbContext db,
    ITenantContext tenant,
    IEmailSender emailSender,
    IOptions<AppOptions> appOptions,
    TimeProvider timeProvider,
    ILogger<AccountService> logger) : IAccountService
{
    public const string GoogleProvider = "Google";

    /// <summary>Stránka Žádosti ve webu (App.tsx) – vedou na ni oznámení správcům.</summary>
    public const string RequestsPath = "/church/requests";

    public async Task<bool> TryLinkExistingAccountAsync(Person person, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(person);
        if (person.UserId is not null || person.NormalizedEmail is null)
        {
            return false;
        }

        // Jen ověřený e-mail – jinak by si kdokoli mohl založit účet na cizí adresu a „převzít“ pozvánku.
        var userId = await db.Users
            .Where(u => u.NormalizedEmail == person.NormalizedEmail && u.EmailConfirmed)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (userId is null)
        {
            return false;
        }

        var alreadyLinked = await db.People.AnyAsync(p => p.UserId == userId, cancellationToken);
        if (alreadyLinked)
        {
            return false;
        }

        person.LinkUser(userId.Value, timeProvider.GetUtcNow());
        return true;
    }

    public async Task SendChurchInvitationAsync(Person person, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(person);
        if (person.Email is null)
        {
            return;
        }

        var churchName = await CurrentChurchNameAsync(cancellationToken);
        var user = await db.Users.AsNoTracking()
            .Where(u => u.NormalizedEmail == person.NormalizedEmail)
            .Select(u => new { u.Language })
            .FirstOrDefaultAsync(cancellationToken);
        var english = user is null ? L.IsEnglish : user.Language == "en";
        var page = user is null ? "register" : "login";
        var link = $"{BaseUrl}/{page}?email={Uri.EscapeDataString(person.Email)}";

        await emailSender.SendAsync(EmailTemplates.ChurchInvitation(person.Email, person.FirstName, churchName, link, $"{BaseUrl}/navod", english), cancellationToken);
    }

    public async Task NotifyJoinApprovedAsync(Guid userId, string churchName, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user?.Email is null)
        {
            return;
        }

        try
        {
            await emailSender.SendAsync(
                EmailTemplates.JoinApproved(user.Email, user.FirstName, churchName, BaseUrl, $"{BaseUrl}/navod", user.Language == "en"),
                cancellationToken);
        }
#pragma warning disable CA1031 // Oznámení je jen bonus – schválení se kvůli nedoručenému e-mailu nesmí vrátit.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogNotificationFailed(logger, ex);
        }
    }

    public async Task NotifyRolesRequestedAsync(Person requester, IReadOnlyList<string> roleNames, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requester);
        var admins = await (
                from person in db.People
                join user in db.Users on person.UserId equals user.Id
                where person.HasAccess && person.ArchivedAt == null && person.Id != requester.Id
                select new { user.Email, user.Language, person.Roles })
            .ToListAsync(cancellationToken);
        admins.RemoveAll(a => a.Email is null || !a.Roles.Contains(Roles.Admin)); // role jsou v DB jako JSON text → filtr v paměti

        var churchName = await CurrentChurchNameAsync(cancellationToken);
        foreach (var admin in admins)
        {
            try
            {
                await emailSender.SendAsync(
                    EmailTemplates.RolesRequested(
                        admin.Email!, churchName, $"{requester.FirstName} {requester.LastName}", roleNames, $"{BaseUrl}{RequestsPath}", admin.Language == "en"),
                    cancellationToken);
            }
#pragma warning disable CA1031 // Žádost už je uložená; nedoručené oznámení ji nesmí shodit.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogNotificationFailed(logger, ex);
            }
        }
    }

    public async Task NotifyRolesDecidedAsync(Person requester, IReadOnlyList<string> roleNames, bool approved, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requester);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == requester.UserId, cancellationToken);
        if (user?.Email is null)
        {
            return;
        }

        var churchName = await CurrentChurchNameAsync(cancellationToken);
        var english = user.Language == "en";
        try
        {
            await emailSender.SendAsync(
                approved
                    ? EmailTemplates.RolesApproved(user.Email, requester.FirstName, churchName, roleNames, $"{BaseUrl}/church", english)
                    : EmailTemplates.RolesRejected(user.Email, requester.FirstName, churchName, roleNames, $"{BaseUrl}/ask", english),
                cancellationToken);
        }
#pragma warning disable CA1031 // Rozhodnutí už je uložené; nedoručené oznámení ho nesmí shodit.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogNotificationFailed(logger, ex);
        }
    }

    public async Task<IReadOnlyDictionary<Guid, AccountInfo>> GetAccountsAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var accounts = await (
                from person in db.People
                join user in db.Users on person.UserId equals user.Id
                select new AccountInfo(
                    person.Id,
                    user.PasswordHash != null,
                    db.UserLogins.Any(l => l.UserId == user.Id && l.LoginProvider == GoogleProvider),
                    user.EmailConfirmed,
                    user.LockoutEnd != null && user.LockoutEnd > now))
            .ToListAsync(cancellationToken);

        return accounts.ToDictionary(a => a.PersonId);
    }

    public Task<string?> GetLanguageAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.Where(u => u.Id == userId).Select(u => (string?)u.Language).FirstOrDefaultAsync(cancellationToken);

    private string BaseUrl => appOptions.Value.PublicBaseUrl.TrimEnd('/');

    private Task<string> CurrentChurchNameAsync(CancellationToken cancellationToken)
    {
        var organizationId = tenant.OrganizationId ?? throw new InvalidOperationException("No current church.");
        return db.Organizations.Where(o => o.Id == organizationId).Select(o => o.Name).FirstAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Notification e-mail could not be sent")]
    private static partial void LogNotificationFailed(ILogger logger, Exception exception);
}
