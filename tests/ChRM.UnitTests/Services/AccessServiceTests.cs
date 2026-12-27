using ChRM.Application.Abstractions;
using ChRM.Application.Admin;
using ChRM.Application.Common;
using ChRM.Domain.Access;
using ChRM.Domain.Audit;
using ChRM.Domain.Common;
using ChRM.Domain.People;
using ChRM.Domain.Services;
using Moq;

namespace ChRM.UnitTests.Services;

// Ukázka: unit testy business logiky s Moq – repozitáře a Identity jsou za rozhraním, test běží bez databáze.
public sealed class AccessServiceTests
{
    private static readonly DateOnly Today = new(2026, 10, 16);

    private readonly Mock<IPersonRepository> _people = new();
    private readonly Mock<IServiceTypeRepository> _serviceTypes = new();
    private readonly Mock<IAccountService> _accounts = new();
    private readonly Mock<IAuditLog> _auditLog = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Person _person;

    public AccessServiceTests()
    {
        _person = Person.Create("Petr", "Správce", "petr@example.com", MembershipStatus.Member, null, DateTimeOffset.UnixEpoch);
        _person.GrantAccess(DateTimeOffset.UnixEpoch);
        _people.Setup(p => p.GetAsync(_person.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_person);

        foreach (var service in new[]
        {
            ServiceType.Create(WellKnownServices.Musician, "Hudebník", null),
            ServiceType.Create(WellKnownServices.BandLeader, "Vedoucí kapely", null, ServiceKind.Leadership),
            ServiceType.Create(WellKnownServices.Elder, "Starší", null, ServiceKind.Leadership),
            ServiceType.Create(WellKnownServices.Vicar, "Vikář", null, ServiceKind.Leadership),
        })
        {
            _serviceTypes.Setup(s => s.GetByCodeAsync(service.Code, It.IsAny<CancellationToken>())).ReturnsAsync(service);
        }

        _serviceTypes.Setup(s => s.ListAsync(false, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Transakce v testu jen spustí operaci.
        _unitOfWork
            .Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task>, CancellationToken>((operation, ct) => operation(ct));
    }

    private AccessService CreateService() => new(
        _people.Object,
        Mock.Of<IOrganizationRepository>(),
        _serviceTypes.Object,
        _accounts.Object,
        _auditLog.Object,
        _unitOfWork.Object,
        FakeCurrentUser.Admin(),
        new FakeClock(Today),
        new SetRolesRequestValidator());

    private void GivenRoles(params string[] roles) => _person.SetRoles(roles, DateTimeOffset.UnixEpoch);

    private void GivenActiveAdmins(int count) =>
        _people.Setup(p => p.CountActiveAdminsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(count);

    [Fact]
    public async Task Last_admin_cannot_be_demoted()
    {
        GivenRoles(Roles.Member, Roles.Admin);
        GivenActiveAdmins(1);

        await Assert.ThrowsAsync<DomainException>(() =>
            CreateService().SetRolesAsync(_person.Id, new SetRolesRequest([Roles.Elder]), CancellationToken.None));

        Assert.Contains(Roles.Admin, _person.Roles);
    }

    [Fact]
    public async Task Admin_can_be_demoted_when_another_admin_exists_and_change_is_audited()
    {
        GivenRoles(Roles.Member, Roles.Admin);
        GivenActiveAdmins(2);

        await CreateService().SetRolesAsync(_person.Id, new SetRolesRequest([Roles.Elder]), CancellationToken.None);

        Assert.Single(_person.Services); // starší = členství ve skupině, ne údaj u osoby
        Assert.DoesNotContain(Roles.Admin, _person.Roles);
        _auditLog.Verify(a => a.Add(It.Is<AuditLogEntry>(e => e.Action == AuditAction.RoleRemoved && e.Details == Roles.Admin)), Times.Once);
        _auditLog.Verify(a => a.Add(It.Is<AuditLogEntry>(e => e.Action == AuditAction.RoleAdded && e.Details == Roles.Elder)), Times.Once);
    }

    [Fact]
    public async Task All_roles_can_be_removed_so_the_person_waits_for_assignment()
    {
        GivenRoles(Roles.Member);

        await CreateService().SetRolesAsync(_person.Id, new SetRolesRequest([]), CancellationToken.None);

        Assert.Empty(_person.Roles);
        Assert.True(_person.HasAccess);
    }

    [Fact]
    public async Task Unknown_role_is_rejected_by_validation()
    {
        await Assert.ThrowsAsync<FluentValidation.ValidationException>(() =>
            CreateService().SetRolesAsync(_person.Id, new SetRolesRequest(["Kuchar"]), CancellationToken.None));
    }

    [Fact]
    public async Task Revoking_access_unlinks_account_and_clears_roles()
    {
        GivenRoles(Roles.Member);

        await CreateService().RevokeAccessAsync(_person.Id, CancellationToken.None);

        // Oprávnění se počítají při každém požadavku – bez propojení a rolí další požadavek do kostela neprojde.
        Assert.False(_person.HasAccess);
        Assert.Null(_person.UserId);
        Assert.Empty(_person.Roles);
        _auditLog.Verify(a => a.Add(It.Is<AuditLogEntry>(e => e.Action == AuditAction.AccessRevoked)), Times.Once);
    }

    [Fact]
    public async Task Last_admin_cannot_lose_access()
    {
        GivenRoles(Roles.Member, Roles.Admin);
        GivenActiveAdmins(1);

        await Assert.ThrowsAsync<DomainException>(() => CreateService().RevokeAccessAsync(_person.Id, CancellationToken.None));
        Assert.True(_person.HasAccess);
    }

    [Fact]
    public async Task Non_admin_cannot_manage_access()
    {
        var service = new AccessService(
            _people.Object, Mock.Of<IOrganizationRepository>(), _serviceTypes.Object, _accounts.Object, _auditLog.Object, _unitOfWork.Object,
            FakeCurrentUser.Leader(), new FakeClock(Today), new SetRolesRequestValidator());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.RevokeAccessAsync(_person.Id, CancellationToken.None));
    }
}
