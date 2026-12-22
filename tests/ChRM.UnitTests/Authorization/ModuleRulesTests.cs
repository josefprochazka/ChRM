using ChRM.Application.Authorization;
using ChRM.Application.Songs;
using ChRM.Domain.Access;
using ChRM.Domain.Organizations;
using ChRM.Domain.Songs;

namespace ChRM.UnitTests.Authorization;

public sealed class ModuleRulesTests
{
    [Fact]
    public void Musician_edits_songs_and_sees_bands_and_schedule_but_not_people()
    {
        var permissions = RolePermissions.Effective([Roles.Musician], ChurchModules.Default);

        Assert.Contains(Permissions.SongsRead, permissions);
        Assert.Contains(Permissions.BandsRead, permissions);
        Assert.Contains(Permissions.ScheduleRead, permissions);
        Assert.Contains(Permissions.SongsEdit, permissions);
        Assert.DoesNotContain(Permissions.BandsManage, permissions);
        Assert.DoesNotContain(Permissions.PeopleDirectory, permissions);
    }

    [Fact]
    public void Band_leader_can_edit_songs()
    {
        Assert.Contains(Permissions.SongsEdit, RolePermissions.Effective([Roles.BandLeader], ChurchModules.Default));
    }

    [Fact]
    public void Disabled_module_removes_its_permissions_even_for_admin()
    {
        var permissions = RolePermissions.Effective([Roles.Admin], [ChurchModules.Schedule]);

        Assert.DoesNotContain(Permissions.SongsRead, permissions);
        Assert.DoesNotContain(Permissions.GroupsManage, permissions);
        Assert.DoesNotContain(Permissions.EldersNotes, permissions);
        Assert.Contains(Permissions.ScheduleRead, permissions);
    }

    [Fact]
    public void Admin_keeps_people_and_access_management_without_modules()
    {
        var permissions = RolePermissions.Effective([Roles.Admin], []);

        Assert.Contains(Permissions.PeopleDirectory, permissions);
        Assert.Contains(Permissions.PeopleManage, permissions);
        Assert.Contains(Permissions.AccessManage, permissions);
        Assert.Contains(Permissions.ChurchManage, permissions);
    }

    [Fact]
    public void Member_without_people_module_does_not_see_people()
    {
        Assert.DoesNotContain(Permissions.PeopleDirectory, RolePermissions.Effective([Roles.Member], ChurchModules.Default));
        Assert.Contains(Permissions.PeopleDirectory, RolePermissions.Effective([Roles.Member], ChurchModules.All));
    }

    [Fact]
    public void Unknown_module_is_rejected()
    {
        var church = Organization.Create("Test", null, null, DateTimeOffset.UtcNow);
        Assert.Throws<ChRM.Domain.Common.DomainException>(() => church.SetModules(["songs", "kuchyne"]));
    }

    [Fact]
    public void New_church_starts_with_default_modules()
    {
        Assert.Equal(ChurchModules.Default, Organization.Create("Test", null, null, DateTimeOffset.UtcNow).Modules);
    }
}

public sealed class SongRulesTests
{
    [Theory]
    [InlineData("Ať požehnán je Bůh", "at pozehnan je buh")]
    [InlineData("  Jak  velký   jsi ", "jak velky jsi")]
    [InlineData("MILOST ÚŽASNÁ", "milost uzasna")]
    public void Song_names_are_normalized_for_duplicates(string name, string expected)
    {
        Assert.Equal(expected, Song.NormalizeName(name));
    }

    [Theory]
    [InlineData("2023-09-16T22:00:00.000Z", "2023-09-17")] // letní čas (UTC+2)
    [InlineData("2023-12-16T23:00:00.000Z", "2023-12-17")] // zimní čas (UTC+1)
    public void Songs_analyzer_dates_become_czech_days(string utc, string expected)
    {
        Assert.Equal(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), SongService.ToLocalDate(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
