using ChRM.Application.Abstractions;
using ChRM.Domain.Access;
using ChRM.Domain.People;

namespace ChRM.Application.Admin;

/// <summary>Business pravidlo: kostel nesmí zůstat bez admina (když jeden vypadne, řídí to další).</summary>
internal static class LastAdminGuard
{
    public static async Task EnsureNotLastAdminAsync(IPersonRepository people, Person person, CancellationToken cancellationToken)
    {
        if (!person.HasRole(Roles.Admin))
        {
            return;
        }

        if (await people.CountActiveAdminsAsync(cancellationToken) <= 1)
        {
            throw new DomainException(L.T(
                "Nelze odebrat posledního admina. Nejdřív povyš jiného člověka na admina.",
                "You cannot remove the last admin. Promote someone else to admin first."));
        }
    }
}
