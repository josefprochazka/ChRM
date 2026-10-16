using ChRM.Domain.Common;
using ChRM.Domain.Groups;
using ChRM.Domain.Notes;
using ChRM.Domain.People;
using ChRM.Domain.Services;

namespace ChRM.UnitTests.Domain;

public sealed class AttendanceRecordTests
{
    [Theory]
    [InlineData("2026-10-12", "2026-10-12")] // pondělí
    [InlineData("2026-10-15", "2026-10-12")] // čtvrtek
    [InlineData("2026-10-18", "2026-10-12")] // neděle patří ještě do týdne od pondělí 12.
    public void Week_starts_on_monday(string date, string expectedMonday)
    {
        Assert.Equal(DateOnly.Parse(expectedMonday), AttendanceRecord.WeekStartOf(DateOnly.Parse(date)));
    }
}

public sealed class PersonTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 16, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Access_requires_an_email()
    {
        var person = Person.Create("Eva", "Nováčková", null, MembershipStatus.NonMember, null, Now);

        Assert.Throws<DomainException>(() => person.GrantAccess(Now));
    }

    [Fact]
    public void Archiving_revokes_access()
    {
        var person = Person.Create("Jan", "Člen", "jan@example.com", MembershipStatus.Member, null, Now);
        person.GrantAccess(Now);

        person.Archive(Now);

        Assert.False(person.HasAccess);
        Assert.True(person.IsArchived);
    }

    [Fact]
    public void Same_service_cannot_be_assigned_twice()
    {
        var person = Person.Create("Marie", "Hudebníková", null, MembershipStatus.Member, null, Now);
        var musician = ServiceType.Create("hudebnik", "Hudebník", null);
        person.AssignService(musician, DateOnly.FromDateTime(Now.DateTime), Guid.CreateVersion7());

        Assert.Throws<DomainException>(() => person.AssignService(musician, DateOnly.FromDateTime(Now.DateTime), Guid.CreateVersion7()));
    }

    [Fact]
    public void Fill_missing_never_overwrites_existing_values()
    {
        var person = Person.Create("Jan", "Člen", "jan@example.com", MembershipStatus.Member, new DateOnly(2020, 1, 1), Now);

        var changed = person.FillMissing("jiny@example.com", new DateOnly(2025, 5, 5), Now);

        Assert.False(changed);
        Assert.Equal("jan@example.com", person.Email);
        Assert.Equal(new DateOnly(2020, 1, 1), person.FirstVisitOn);
    }

    [Theory]
    [InlineData("Hudebník")]
    [InlineData("hudebnik!")]
    [InlineData("-kava")]
    public void Service_code_must_be_a_simple_slug(string code) =>
        Assert.Throws<DomainException>(() => ServiceType.Create(code, "Název", null));
}

public sealed class CareAssignmentTests
{
    [Fact]
    public void Person_cannot_care_for_themselves()
    {
        var id = Guid.CreateVersion7();
        Assert.Throws<DomainException>(() => CareAssignment.Create(id, id, new DateOnly(2026, 1, 1)));
    }
}
