using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using RoleNames = ChRM.Domain.Access.Roles;

namespace ChRM.UnitTests;

internal sealed class FakeCurrentUser(Guid personId, params string[] roles) : ICurrentUser
{
    public bool IsAuthenticated => true;

    public bool IsSignedIn => true;

    public Guid UserId { get; } = Guid.CreateVersion7();

    public bool IsPlatformAdmin => false;

    public Guid PersonId { get; } = personId;

    public Guid OrganizationId { get; } = Guid.CreateVersion7();

    public IReadOnlyCollection<string> Roles { get; } = roles;

    public IReadOnlyCollection<string> Modules { get; init; } = ChRM.Domain.Organizations.ChurchModules.All;

    public IReadOnlySet<string> Permissions => ChRM.Application.Authorization.RolePermissions.Effective(Roles, Modules);

    public static FakeCurrentUser Admin() => new(Guid.CreateVersion7(), RoleNames.Member, RoleNames.Admin);

    public static FakeCurrentUser Leader(Guid? personId = null) =>
        new(personId ?? Guid.CreateVersion7(), RoleNames.Member, RoleNames.Leader);

    public static FakeCurrentUser Member(Guid? personId = null) => new(personId ?? Guid.CreateVersion7(), RoleNames.Member);
}

internal sealed class FakeClock(DateOnly today) : IAppClock
{
    public DateTimeOffset Now { get; } = new(today.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);

    public DateOnly Today { get; } = today;
}
