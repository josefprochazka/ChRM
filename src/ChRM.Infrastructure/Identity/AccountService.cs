using System.Text;
using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Domain.Access;
using ChRM.Domain.Common;
using ChRM.Domain.People;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ChRM.Infrastructure.Identity;

internal sealed class AccountService(
    UserManager<AppUser> userManager,
    ChrmDbContext db,
    ITenantContext tenant,
    IEmailSender emailSender,
    IOptions<AppOptions> appOptions,
    TimeProvider timeProvider) : IAccountService
{
    public const string GoogleProvider = "Google";

    public async Task<bool> EnsureAccountAsync(Person person, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(person);
        var email = person.Email ?? throw new DomainException("Účet lze založit jen člověku s e-mailem.");

        var user = await FindByPersonAsync(person.Id, cancellationToken);
        if (user is not null)
        {
            if (!string.Equals(user.NormalizedEmail, userManager.NormalizeEmail(email), StringComparison.Ordinal))
            {
                // E-mail osoby se změnil, zatímco neměla přístup → účet převezme nový e-mail, potvrzení znovu.
                EnsureSucceeded(await userManager.SetEmailAsync(user, email));
                EnsureSucceeded(await userManager.SetUserNameAsync(user, email));
            }

            return false;
        }

        user = new AppUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            PersonId = person.Id,
            OrganizationId = person.OrganizationId,
            LockoutEnabled = true,
        };

        // Účet bez hesla – heslo si člověk nastaví z pozvánky, nebo se přihlásí přes Google.
        EnsureSucceeded(await userManager.CreateAsync(user));
        EnsureSucceeded(await userManager.AddToRoleAsync(user, Roles.Member));
        return true;
    }

    public async Task SendInvitationAsync(Guid personId, CancellationToken cancellationToken)
    {
        var user = await GetByPersonAsync(personId, cancellationToken);
        var firstName = await db.People.Where(p => p.Id == personId).Select(p => p.FirstName).FirstAsync(cancellationToken);

        var token = await userManager.GenerateUserTokenAsync(user, InvitationTokenProvider.ProviderName, InvitationTokenProvider.Purpose);
        var link = BuildLink("accept-invitation", user.Id, token);

        await emailSender.SendAsync(EmailTemplates.Invitation(user.Email!, firstName, link), cancellationToken);
    }

    public async Task InvalidateSessionsAsync(Guid personId, CancellationToken cancellationToken)
    {
        var user = await FindByPersonAsync(personId, cancellationToken);
        if (user is not null)
        {
            EnsureSucceeded(await userManager.UpdateSecurityStampAsync(user));
        }
    }

    public async Task<IReadOnlyList<string>> GetRolesAsync(Guid personId, CancellationToken cancellationToken)
    {
        var user = await FindByPersonAsync(personId, cancellationToken);
        return user is null ? [] : [.. await userManager.GetRolesAsync(user)];
    }

    public async Task<IReadOnlyDictionary<Guid, AccountInfo>> GetAccountsAsync(CancellationToken cancellationToken)
    {
        var organizationId = RequireOrganization();
        var now = timeProvider.GetUtcNow();

        var users = await db.Users.AsNoTracking()
            .Where(u => u.OrganizationId == organizationId)
            .Select(u => new
            {
                u.Id,
                u.PersonId,
                HasPassword = u.PasswordHash != null,
                u.EmailConfirmed,
                IsLockedOut = u.LockoutEnd != null && u.LockoutEnd > now,
                HasGoogle = db.UserLogins.Any(l => l.UserId == u.Id && l.LoginProvider == GoogleProvider),
                Roles = db.UserRoles.Where(ur => ur.UserId == u.Id)
                    .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return users.ToDictionary(
            u => u.PersonId,
            u => new AccountInfo(u.PersonId, u.Roles, u.HasPassword, u.HasGoogle, u.EmailConfirmed, u.IsLockedOut));
    }

    public async Task AddToRoleAsync(Guid personId, string role, CancellationToken cancellationToken)
    {
        var user = await GetByPersonAsync(personId, cancellationToken);
        if (!await userManager.IsInRoleAsync(user, role))
        {
            EnsureSucceeded(await userManager.AddToRoleAsync(user, role));
        }
    }

    public async Task RemoveFromRoleAsync(Guid personId, string role, CancellationToken cancellationToken)
    {
        var user = await GetByPersonAsync(personId, cancellationToken);
        if (await userManager.IsInRoleAsync(user, role))
        {
            EnsureSucceeded(await userManager.RemoveFromRoleAsync(user, role));
        }
    }

    public Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken)
    {
        var organizationId = RequireOrganization();
        return (
            from user in db.Users
            join userRole in db.UserRoles on user.Id equals userRole.UserId
            join role in db.Roles on userRole.RoleId equals role.Id
            join person in db.People on user.PersonId equals person.Id
            where role.Name == Roles.Admin
                  && user.OrganizationId == organizationId
                  && person.HasAccess
                  && person.ArchivedAt == null
            select user.Id).CountAsync(cancellationToken);
    }

    private string BuildLink(string path, Guid userId, string token)
    {
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var baseUrl = appOptions.Value.PublicBaseUrl.TrimEnd('/');
        return $"{baseUrl}/{path}?userId={userId:D}&token={encodedToken}";
    }

    private Guid RequireOrganization() =>
        tenant.OrganizationId ?? throw new InvalidOperationException("Není určená organizace.");

    private Task<AppUser?> FindByPersonAsync(Guid personId, CancellationToken cancellationToken)
    {
        var organizationId = RequireOrganization();
        return userManager.Users.FirstOrDefaultAsync(u => u.PersonId == personId && u.OrganizationId == organizationId, cancellationToken);
    }

    private async Task<AppUser> GetByPersonAsync(Guid personId, CancellationToken cancellationToken) =>
        await FindByPersonAsync(personId, cancellationToken)
        ?? throw new DomainException("Člověk nemá přihlašovací účet. Nejdřív mu dejte přístup.");

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (result.Succeeded)
        {
            return;
        }

        if (result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            throw new ConflictException("Tento e-mail už používá jiný účet.");
        }

        throw new DomainException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
