using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Churches;
using ChRM.Application.Common;
using ChRM.Application.People;

namespace ChRM.Application.Profile;

/// <summary>
/// Já v aktuálním kostele: osoba, role, oprávnění. React z toho staví pravidla viditelnosti (CASL) –
/// pravidla se počítají jen tady na serveru, frontend je nepřepisuje.
/// </summary>
public sealed record ChurchMeDto(
    Guid ChurchId,
    string ChurchName,
    Guid PersonId,
    string FirstName,
    string LastName,
    string? Email,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> ServiceCodes,
    IReadOnlyList<string> Sections,
    IReadOnlyList<Guid> LedGroupIds,
    IReadOnlyList<Guid> MemberGroupIds,
    bool PrivacyNoticePending,
    int PendingJoinRequests,
    int PendingRoleRequests,
    IReadOnlyDictionary<string, IReadOnlyList<string>> RoleGuide,
    IReadOnlyList<ServiceTagDto> Tags,
    string? Nickname,
    bool ShowNickname,
    bool RolesChecked);

/// <summary>Moje přezdívka a jestli mě pod ní mají vidět ostatní.</summary>
public sealed record SetMyNicknameRequest(string? Nickname, bool ShowNickname);

public sealed record AiKeyDto(string Provider, string Hint);

/// <summary>Já jako účet (platí pro celou platformu) + kostely, do kterých patřím, + aktuální kostel.</summary>
public sealed record MeDto(
    Guid UserId,
    string Email,
    string FirstName,
    string LastName,
    string Language,
    bool IsPlatformAdmin,
    bool HasPassword,
    bool HasGoogleLogin,
    AiKeyDto? AiKey,
    IReadOnlyList<MyChurchDto> Churches,
    ChurchMeDto? Church);

public interface IMeService
{
    Task<ChurchMeDto> GetChurchAsync(CancellationToken cancellationToken);

    /// <summary>Má přihlášený uživatel danou službu? (Admin má přístup ke všem sekcím.)</summary>
    Task<bool> HasServiceAsync(string serviceCode, CancellationToken cancellationToken);

    /// <summary>Člověk odklikl informaci o tom, jaké údaje o něm kostel vede.</summary>
    Task AcknowledgePrivacyNoticeAsync(CancellationToken cancellationToken);

    /// <summary>„OK, mám všechno“ – otázka na role se už neukáže.</summary>
    Task ConfirmRolesAsync(CancellationToken cancellationToken);

    Task SetNicknameAsync(SetMyNicknameRequest request, CancellationToken cancellationToken);
}

internal sealed class MeService(
    IPersonRepository people,
    IGroupRepository groups,
    IOrganizationRepository organizations,
    IJoinRequestRepository joinRequests,
    IRoleRequestRepository roleRequests,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock) : IMeService
{
    /// <summary>Role vysvětlené v návodu – ukazuje se, co v tomhle kostele opravdu smí.</summary>
    private static readonly string[] GuideRoles = [Domain.Access.Roles.NonMember, Domain.Access.Roles.Member, Domain.Access.Roles.Serving, Domain.Access.Roles.Musician];

    public async Task<ChurchMeDto> GetChurchAsync(CancellationToken cancellationToken)
    {
        var person = await people.GetAsync(currentUser.PersonId, cancellationToken)
            ?? throw new NotFoundException(L.T("Člověk", "Person"), currentUser.PersonId);
        var church = await organizations.GetCurrentAsync(cancellationToken);
        var serviceCodes = await people.GetServiceCodesAsync(person.Id, cancellationToken);
        var isAdmin = currentUser.IsAdmin();

        return new ChurchMeDto(
            church.Id,
            church.Name,
            person.Id,
            person.FirstName,
            person.LastName,
            person.Email,
            [.. currentUser.Roles],
            [.. currentUser.Permissions.Order(StringComparer.Ordinal)],
            serviceCodes,
            [.. ServiceSections.RequiredServiceCodes
                .Where(s => isAdmin || serviceCodes.Contains(s.Value, StringComparer.Ordinal))
                .Select(s => s.Key)],
            await groups.GetLedGroupIdsAsync(person.Id, cancellationToken),
            await groups.GetMemberGroupIdsAsync(person.Id, cancellationToken),
            person.PrivacyNoticeSeenAt is null,
            currentUser.HasPermission(Permissions.AccessManage) ? await joinRequests.CountPendingAsync(cancellationToken) : 0,
            currentUser.HasPermission(Permissions.AccessManage) ? await roleRequests.CountPendingAsync(cancellationToken) : 0,
            GuideRoles.ToDictionary(
                role => role,
                IReadOnlyList<string> (role) => [.. RolePermissions.Effective([role], church.CustomRolePermissions).Order(StringComparer.Ordinal)]),
            await people.ListTagsAsync(person.Id, cancellationToken),
            person.Nickname,
            person.ShowNickname,
            person.RolesCheckedAt is not null);
    }

    public async Task<bool> HasServiceAsync(string serviceCode, CancellationToken cancellationToken) =>
        currentUser.IsAdmin()
        || (await people.GetServiceCodesAsync(currentUser.PersonId, cancellationToken)).Contains(serviceCode, StringComparer.Ordinal);

    public async Task AcknowledgePrivacyNoticeAsync(CancellationToken cancellationToken)
    {
        var person = await people.GetAsync(currentUser.PersonId, cancellationToken)
            ?? throw new NotFoundException(L.T("Člověk", "Person"), currentUser.PersonId);
        person.MarkPrivacyNoticeSeen(clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ConfirmRolesAsync(CancellationToken cancellationToken)
    {
        var person = await people.GetAsync(currentUser.PersonId, cancellationToken)
            ?? throw new NotFoundException(L.T("Člověk", "Person"), currentUser.PersonId);
        person.MarkRolesChecked(clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task SetNicknameAsync(SetMyNicknameRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var person = await people.GetAsync(currentUser.PersonId, cancellationToken)
            ?? throw new NotFoundException(L.T("Člověk", "Person"), currentUser.PersonId);
        person.SetNickname(request.Nickname, clock.Now);
        person.SetShowNickname(request.ShowNickname, clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
