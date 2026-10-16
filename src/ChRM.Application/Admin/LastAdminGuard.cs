using ChRM.Application.Abstractions;
using ChRM.Domain.Access;
using ChRM.Domain.Common;

namespace ChRM.Application.Admin;

/// <summary>Business pravidlo: společenství nesmí zůstat bez admina.</summary>
internal static class LastAdminGuard
{
    public static async Task EnsureNotLastAdminAsync(IAccountService accounts, Guid personId, CancellationToken cancellationToken)
    {
        var roles = await accounts.GetRolesAsync(personId, cancellationToken);
        if (!roles.Contains(Roles.Admin))
        {
            return;
        }

        if (await accounts.CountActiveAdminsAsync(cancellationToken) <= 1)
        {
            throw new DomainException("Nelze odebrat posledního admina. Nejdřív povyšte jiného člověka na admina.");
        }
    }
}
