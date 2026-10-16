using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Application.People;
using Moq;

namespace ChRM.UnitTests.Services;

public sealed class PeopleServiceTests
{
    private readonly Mock<IPersonRepository> _people = new();

    public PeopleServiceTests() =>
        _people.Setup(p => p.SearchAsync(It.IsAny<PersonFilter>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<PersonListItemDto>([], 1, 50, 0));

    private PeopleService CreateService(FakeCurrentUser user) => new(
        _people.Object,
        Mock.Of<IServiceTypeRepository>(),
        Mock.Of<IAccountService>(),
        Mock.Of<IAuditLog>(),
        Mock.Of<IUnitOfWork>(),
        user,
        new FakeClock(new DateOnly(2026, 10, 16)),
        new PersonFilterValidator(),
        new CreatePersonRequestValidator(),
        new UpdatePersonRequestValidator(),
        new AssignServiceRequestValidator());

    [Fact]
    public async Task Member_search_does_not_load_contact_details()
    {
        await CreateService(FakeCurrentUser.Member()).SearchAsync(new PersonFilter(), CancellationToken.None);

        _people.Verify(p => p.SearchAsync(It.IsAny<PersonFilter>(), false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Leader_search_includes_contact_details()
    {
        await CreateService(FakeCurrentUser.Leader()).SearchAsync(new PersonFilter(), CancellationToken.None);

        _people.Verify(p => p.SearchAsync(It.IsAny<PersonFilter>(), true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Member_cannot_use_detail_filters()
    {
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            CreateService(FakeCurrentUser.Member()).SearchAsync(new PersonFilter { HasAccess = true }, CancellationToken.None));
    }

    [Fact]
    public async Task Archived_people_are_shown_only_to_admins()
    {
        await CreateService(FakeCurrentUser.Leader()).SearchAsync(new PersonFilter { IncludeArchived = true }, CancellationToken.None);

        _people.Verify(p => p.SearchAsync(It.Is<PersonFilter>(f => !f.IncludeArchived), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Member_cannot_create_people()
    {
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            CreateService(FakeCurrentUser.Member()).CreateAsync(
                new CreatePersonRequest("Jan", "Nový", null, ChRM.Domain.People.MembershipStatus.NonMember, null), CancellationToken.None));
    }
}
