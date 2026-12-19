using ChRM.Application.Churches;

namespace ChRM.UnitTests.Domain;

public sealed class PersonNameMatcherTests
{
    [Theory]
    [InlineData("Dan Novák", "Dan", "")] // v rozpisu jen křestní jméno
    [InlineData("dan novak", "Dan", "Novák")] // bez diakritiky a velikosti písmen
    [InlineData("Novák Dan", "Dan", "Novák")] // obrácené pořadí
    [InlineData("Dan", "Dan", "Novák")] // jen křestní jméno zadané
    [InlineData("Dan N", "Dan", "Novák")]
    public void Matches_same_first_name_and_last_name_initial(string typed, string firstName, string lastName)
    {
        Assert.True(PersonNameMatcher.Matches(PersonNameMatcher.Split(typed), firstName, lastName));
    }

    [Theory]
    [InlineData("Daniel Novák", "Dan", "Novák")]
    [InlineData("Dan Svoboda", "Dan", "Novák")]
    [InlineData("Jana", "Dan", "")]
    public void Does_not_match_other_people(string typed, string firstName, string lastName)
    {
        Assert.False(PersonNameMatcher.Matches(PersonNameMatcher.Split(typed), firstName, lastName));
    }

    [Fact]
    public void Display_shows_only_the_last_name_initial()
    {
        Assert.Equal("Jana N.", PersonNameMatcher.Display("Jana", "Nováková"));
        Assert.Equal("Dan", PersonNameMatcher.Display("Dan", ""));
    }
}
