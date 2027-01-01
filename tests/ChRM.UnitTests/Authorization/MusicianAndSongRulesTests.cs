using ChRM.Application.Authorization;
using ChRM.Application.Songs;
using ChRM.Domain.Access;
using ChRM.Domain.Songs;

namespace ChRM.UnitTests.Authorization;

public sealed class MusicianRulesTests
{
    [Fact]
    public void Musician_edits_songs_and_the_whole_rota_but_not_people()
    {
        var permissions = RolePermissions.Effective([Roles.Musician]);

        Assert.Contains(Permissions.SongsRead, permissions);
        Assert.Contains(Permissions.BandsRead, permissions);
        Assert.Contains(Permissions.ScheduleRead, permissions);
        Assert.Contains(Permissions.ScheduleEdit, permissions);
        Assert.DoesNotContain(Permissions.ScheduleSetup, permissions);
        Assert.Contains(Permissions.SongsEdit, permissions);
        Assert.Contains(Permissions.SongsHidden, permissions);
        Assert.DoesNotContain(Permissions.BandsManage, permissions);
        Assert.DoesNotContain(Permissions.PeopleDirectory, permissions);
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
