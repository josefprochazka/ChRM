using ChRM.Application.Abstractions;
using ChRM.Application.Churches;
using ChRM.Application.Common;
using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.Domain.Organizations;
using ChRM.Domain.People;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ChRM.Infrastructure.Identity;

/// <summary>
/// Kostely z pohledu účtu (jako skupiny na Facebooku): moje kostely, založení, přepnutí, vstup přes odkaz.
/// Jediné místo kromě přihlášení, které vědomě pracuje napříč kostely – zápisy vždy přes TenantContext.Use.
/// </summary>
internal sealed partial class ChurchDirectory(
    ChrmDbContext db,
    TenantContext tenant,
    ICurrentUser currentUser,
    IAppClock clock,
    IEmailSender emailSender,
    IOptions<AppOptions> appOptions,
    ILogger<ChurchDirectory> logger) : IChurchDirectory
{
    /// <summary>Ochrana proti spamu – kolik kostelů smí jeden účet založit.</summary>
    private const int MaxChurchesPerUser = 5;

    public async Task<IReadOnlyList<MyChurchDto>> ListMineAsync(CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var current = currentUser.IsAuthenticated ? currentUser.OrganizationId : (Guid?)null;
        var rows = await AllPeople()
            .Where(p => p.UserId == userId && p.HasAccess && p.ArchivedAt == null)
            .Join(db.Organizations.Where(o => o.BlockedAt == null), p => p.OrganizationId, o => o.Id, (p, o) => new { o.Id, o.Name, o.City, p.Roles })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return [.. rows
            .OrderBy(r => r.Name, StringComparer.CurrentCulture)
            .Select(r => new MyChurchDto(r.Id, r.Name, r.City, r.Roles, r.Id == current))];
    }

    public async Task<MyChurchDto> CreateAsync(CreateChurchRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (appOptions.Value.OnlyPlatformAdminCreatesChurches && !currentUser.IsPlatformAdmin)
        {
            throw new DomainException(L.T(
                "Nový kostel teď může založit jen správce. Do svého kostela se přidáš odkazem od jeho správce.",
                "Only the administrator can create a new church right now. Join yours with a link from its admin."));
        }

        var user = await GetUserAsync(cancellationToken);
        var created =await db.Organizations.CountAsync(o => o.CreatedByUserId == user.Id, cancellationToken);
        if (created >= MaxChurchesPerUser)
        {
            throw new DomainException(L.T(
                $"Jeden účet může založit nejvýš {MaxChurchesPerUser} kostelů.",
                $"One account can create at most {MaxChurchesPerUser} churches."));
        }

        var (church, founder) = ChurchSetup.Create(db, tenant, user, request.Name, request.City, clock.Now);
        await db.SaveChangesAsync(cancellationToken);

        return new MyChurchDto(church.Id, church.Name, church.City, founder.Roles, true);
    }

    public async Task SwitchAsync(Guid churchId, CancellationToken cancellationToken)
    {
        var user = await GetUserAsync(cancellationToken);
        var isMember = await AllPeople()
            .AnyAsync(p => p.OrganizationId == churchId && p.UserId == user.Id && p.HasAccess && p.ArchivedAt == null, cancellationToken)
            && await db.Organizations.AnyAsync(o => o.Id == churchId && o.BlockedAt == null, cancellationToken);
        if (!isMember)
        {
            throw new NotFoundException(L.T("Kostel", "Church"), churchId);
        }

        user.CurrentOrganizationId = churchId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<InviteInfoDto> GetInviteInfoAsync(string inviteCode, CancellationToken cancellationToken)
    {
        var church = await FindByCodeAsync(inviteCode, cancellationToken);
        if (!currentUser.IsSignedIn)
        {
            return new InviteInfoDto(church.Name, church.City, false, false);
        }

        var userId = currentUser.UserId;
        var isMember = await AllPeople()
            .AnyAsync(p => p.OrganizationId == church.Id && p.UserId == userId && p.HasAccess && p.ArchivedAt == null, cancellationToken);
        var pending = await db.JoinRequests.IgnoreQueryFilters([ChrmDbContext.TenantFilter])
            .AnyAsync(r => r.OrganizationId == church.Id && r.UserId == userId && r.Status == JoinRequestStatus.Pending, cancellationToken);
        return new InviteInfoDto(church.Name, church.City, isMember, pending);
    }

    public async Task<JoinResultDto> JoinAsync(string inviteCode, JoinChurchRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var church = await FindByCodeAsync(inviteCode, cancellationToken);
        var user = await GetUserAsync(cancellationToken);
        var now = clock.Now;
        tenant.Use(church.Id);

        var person = await db.People.FirstOrDefaultAsync(p => p.UserId == user.Id, cancellationToken);
        if (person is { HasAccess: true, IsArchived: false })
        {
            user.CurrentOrganizationId = church.Id;
            await db.SaveChangesAsync(cancellationToken);
            return new JoinResultDto(true, false);
        }

        // Admin ho už pozval e-mailem → odkaz stačí, rovnou dovnitř.
        var invited = user.EmailConfirmed
            ? await db.People.FirstOrDefaultAsync(
                p => p.NormalizedEmail == user.NormalizedEmail && p.UserId == null && p.HasAccess && p.ArchivedAt == null,
                cancellationToken)
            : null;
        if (invited is not null)
        {
            invited.LinkUser(user.Id, now);
            db.AuditLog.Add(AuditLogEntry.Create(AuditAction.AccountLinked, invited.Id, invited.Id, null, now));
            user.CurrentOrganizationId = church.Id;
            await db.SaveChangesAsync(cancellationToken);
            return new JoinResultDto(true, false);
        }

        var pending = await db.JoinRequests.AnyAsync(r => r.UserId == user.Id && r.Status == JoinRequestStatus.Pending, cancellationToken);
        if (!pending)
        {
            // „To jsem já“ – uloží se jen u osoby, která je v tomto kostele a ještě nemá účet.
            var claimed = request.ClaimedPersonId is { } claimedId
                && await db.People.AnyAsync(p => p.Id == claimedId && p.UserId == null && p.ArchivedAt == null, cancellationToken)
                ? request.ClaimedPersonId
                : null;
            db.JoinRequests.Add(JoinRequest.Create(user.Id, user.FirstName, user.LastName, user.Email!, request.Message, now, claimed));
            await db.SaveChangesAsync(cancellationToken);
            await NotifyAdminsAsync(church, $"{user.FirstName} {user.LastName}".Trim(), cancellationToken);
        }

        return new JoinResultDto(false, true);
    }

    public async Task<IReadOnlyList<PersonSuggestionDto>> SuggestPeopleAsync(string inviteCode, string name, CancellationToken cancellationToken)
    {
        RequireUser();
        var words = PersonNameMatcher.Split(name);
        if (words.Count == 0 || words[0].Length < 2)
        {
            return [];
        }

        var church = await FindByCodeAsync(inviteCode, cancellationToken);
        tenant.Use(church.Id);

        // Kdo už v kostele je, návrhy nepotřebuje.
        var userId = currentUser.UserId;
        if (await db.People.AnyAsync(p => p.UserId == userId && p.HasAccess && p.ArchivedAt == null, cancellationToken))
        {
            return [];
        }

        var candidates = await db.People.AsNoTracking()
            .Where(p => p.UserId == null && p.ArchivedAt == null)
            .Select(p => new { p.Id, p.FirstName, p.LastName })
            .ToListAsync(cancellationToken);

        return [.. candidates
            .Where(c => PersonNameMatcher.Matches(words, c.FirstName, c.LastName))
            .OrderBy(c => c.FirstName, StringComparer.CurrentCulture)
            .Take(5)
            .Select(c => new PersonSuggestionDto(c.Id, PersonNameMatcher.Display(c.FirstName, c.LastName)))];
    }

    public async Task<int> LinkInvitationsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is not { EmailConfirmed: true, NormalizedEmail: not null })
        {
            return 0;
        }

        var invitations = await AllPeople()
            .Where(p => p.NormalizedEmail == user.NormalizedEmail && p.UserId == null && p.HasAccess && p.ArchivedAt == null)
            .Where(p => !AllPeople().Any(o => o.OrganizationId == p.OrganizationId && o.UserId == userId))
            .ToListAsync(cancellationToken);

        var now = clock.Now;
        foreach (var person in invitations)
        {
            // Každý kostel zvlášť – pojistka v SaveChanges hlídá, že se nezapisuje do cizích dat.
            tenant.Use(person.OrganizationId);
            person.LinkUser(userId, now);
            db.AuditLog.Add(AuditLogEntry.Create(AuditAction.AccountLinked, person.Id, person.Id, null, now));
            await db.SaveChangesAsync(cancellationToken);
        }

        if (invitations.Count > 0 && user.CurrentOrganizationId is null)
        {
            user.CurrentOrganizationId = invitations[0].OrganizationId;
            await db.SaveChangesAsync(cancellationToken);
        }

        return invitations.Count;
    }

    private IQueryable<Person> AllPeople() => db.People.IgnoreQueryFilters([ChrmDbContext.TenantFilter]);

    private async Task<Organization> FindByCodeAsync(string inviteCode, CancellationToken cancellationToken)
    {
        var code = (inviteCode ?? string.Empty).Trim();
        return await db.Organizations.FirstOrDefaultAsync(o => o.InviteCode == code && o.BlockedAt == null, cancellationToken)
            ?? throw new NotFoundException(L.T("Pozvánka", "Invitation"), code);
    }

    private Guid RequireUser() => currentUser.IsSignedIn ? currentUser.UserId : throw new ForbiddenAccessException();

    private async Task<AppUser> GetUserAsync(CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        return await db.Users.FirstAsync(u => u.Id == userId, cancellationToken);
    }

    private async Task NotifyAdminsAsync(Organization church, string requesterName, CancellationToken cancellationToken)
    {
        var admins = await (
                from person in db.People
                join user in db.Users on person.UserId equals user.Id
                where person.HasAccess && person.ArchivedAt == null
                select new { user.Email, user.Language, person.Roles })
            .ToListAsync(cancellationToken);
        admins.RemoveAll(a => !a.Roles.Contains(Roles.Admin)); // role jsou v DB jako JSON text → filtr v paměti

        var link = $"{appOptions.Value.PublicBaseUrl.TrimEnd('/')}{AccountService.RequestsPath}";
        foreach (var admin in admins.Where(a => a.Email is not null))
        {
            try
            {
                await emailSender.SendAsync(
                    EmailTemplates.JoinRequested(admin.Email!, church.Name, requesterName, link, admin.Language == "en"),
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Join request notification could not be sent")]
    private static partial void LogNotificationFailed(ILogger logger, Exception exception);
}
