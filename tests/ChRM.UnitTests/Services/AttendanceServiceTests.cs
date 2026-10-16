using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Application.Groups;
using ChRM.Application.People;
using ChRM.Domain.Common;
using ChRM.Domain.Groups;
using Moq;

namespace ChRM.UnitTests.Services;

public sealed class AttendanceServiceTests
{
    private static readonly DateOnly Today = new(2026, 10, 15); // čtvrtek
    private static readonly Guid GroupId = Guid.CreateVersion7();
    private static readonly Guid LeaderId = Guid.CreateVersion7();
    private static readonly PersonRefDto Member = new(Guid.CreateVersion7(), "Jan", "Člen");

    private readonly Mock<IGroupRepository> _groups = new();
    private readonly Mock<IAttendanceRepository> _attendance = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    public AttendanceServiceTests()
    {
        _groups.Setup(g => g.GetAccessInfoAsync(GroupId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GroupAccessInfo(GroupId, LeaderId, IsArchived: false));
        _groups.Setup(g => g.GetActiveMembersAsync(GroupId, It.IsAny<CancellationToken>())).ReturnsAsync([Member]);
        _attendance.Setup(a => a.GetForWeekAsync(GroupId, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    private AttendanceService CreateService(FakeCurrentUser user) =>
        new(_groups.Object, _attendance.Object, _unitOfWork.Object, user, new FakeClock(Today), new SaveAttendanceRequestValidator());

    [Fact]
    public async Task Leader_records_attendance_for_the_week_of_any_given_day()
    {
        var service = CreateService(FakeCurrentUser.Leader(LeaderId));

        await service.SaveWeekAsync(GroupId, new SaveAttendanceRequest(Today, [new AttendanceMarkDto(Member.Id, true)]), CancellationToken.None);

        _attendance.Verify(a => a.Add(It.Is<AttendanceRecord>(r =>
            r.PersonId == Member.Id && r.Present && r.WeekStart == new DateOnly(2026, 10, 12) && r.RecordedByPersonId == LeaderId)), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Leader_of_another_group_is_forbidden()
    {
        var service = CreateService(FakeCurrentUser.Leader());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.SaveWeekAsync(GroupId, new SaveAttendanceRequest(Today, [new AttendanceMarkDto(Member.Id, true)]), CancellationToken.None));

        _attendance.Verify(a => a.Add(It.IsAny<AttendanceRecord>()), Times.Never);
    }

    [Fact]
    public async Task Member_of_the_group_cannot_see_attendance()
    {
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            CreateService(FakeCurrentUser.Member(Member.Id)).GetOverviewAsync(GroupId, null, null, CancellationToken.None));
    }

    [Fact]
    public async Task Attendance_cannot_be_recorded_for_a_future_week()
    {
        var service = CreateService(FakeCurrentUser.Admin());

        await Assert.ThrowsAsync<DomainException>(() =>
            service.SaveWeekAsync(GroupId, new SaveAttendanceRequest(Today.AddDays(7), [new AttendanceMarkDto(Member.Id, true)]), CancellationToken.None));
    }

    [Fact]
    public async Task Person_outside_the_group_cannot_get_a_new_record()
    {
        var service = CreateService(FakeCurrentUser.Admin());

        await Assert.ThrowsAsync<DomainException>(() =>
            service.SaveWeekAsync(GroupId, new SaveAttendanceRequest(Today, [new AttendanceMarkDto(Guid.CreateVersion7(), true)]), CancellationToken.None));
    }

    [Fact]
    public async Task Overview_counts_presence_per_person_across_weeks()
    {
        _attendance.Setup(a => a.GetRangeAsync(GroupId, It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new AttendanceEntryDto(Member.Id, new DateOnly(2026, 10, 5), true),
                new AttendanceEntryDto(Member.Id, new DateOnly(2026, 10, 12), false),
            ]);

        var overview = await CreateService(FakeCurrentUser.Leader(LeaderId))
            .GetOverviewAsync(GroupId, new DateOnly(2026, 9, 28), Today, CancellationToken.None);

        Assert.Equal([new DateOnly(2026, 9, 28), new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 12)], overview.Weeks);
        var row = Assert.Single(overview.People);
        Assert.Equal([null, true, false], row.Weeks);
        Assert.Equal(1, row.PresentCount);
    }
}
