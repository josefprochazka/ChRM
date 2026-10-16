using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;

namespace ChRM.Application.Profile;

/// <summary>
/// Kdo jsem a co smím. React z toho staví pravidla viditelnosti (CASL) –
/// pravidla se počítají jen tady na serveru, frontend je nepřepisuje.
/// </summary>
public sealed record MeDto(
    Guid PersonId,
    string FirstName,
    string LastName,
    string? Email,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> ServiceCodes,
    IReadOnlyList<string> Sections,
    IReadOnlyList<Guid> LedGroupIds,
    IReadOnlyList<Guid> MemberGroupIds);

public interface IMeService
{
    Task<MeDto> GetAsync(CancellationToken cancellationToken);

    /// <summary>Má přihlášený uživatel danou službu? (Admin má přístup ke všem sekcím.)</summary>
    Task<bool> HasServiceAsync(string serviceCode, CancellationToken cancellationToken);
}

internal sealed class MeService(
    IPersonRepository people,
    IGroupRepository groups,
    ICurrentUser currentUser) : IMeService
{
    public async Task<MeDto> GetAsync(CancellationToken cancellationToken)
    {
        var person = await people.GetAsync(currentUser.PersonId, cancellationToken)
            ?? throw new NotFoundException("Člověk", currentUser.PersonId);
        var serviceCodes = await people.GetServiceCodesAsync(person.Id, cancellationToken);
        var isAdmin = currentUser.IsAdmin();

        return new MeDto(
            person.Id,
            person.FirstName,
            person.LastName,
            person.Email,
            [.. currentUser.Roles],
            [.. RolePermissions.ForRoles(currentUser.Roles).Order(StringComparer.Ordinal)],
            serviceCodes,
            [.. ServiceSections.RequiredServiceCodes
                .Where(s => isAdmin || serviceCodes.Contains(s.Value, StringComparer.Ordinal))
                .Select(s => s.Key)],
            await groups.GetLedGroupIdsAsync(person.Id, cancellationToken),
            await groups.GetMemberGroupIdsAsync(person.Id, cancellationToken));
    }

    public async Task<bool> HasServiceAsync(string serviceCode, CancellationToken cancellationToken) =>
        currentUser.IsAdmin()
        || (await people.GetServiceCodesAsync(currentUser.PersonId, cancellationToken)).Contains(serviceCode, StringComparer.Ordinal);
}
