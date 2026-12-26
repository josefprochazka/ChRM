using ChRM.Application.Songs;

namespace ChRM.UnitTests.Songs;

public sealed class SongTitleMatcherTests
{
    private static readonly string[] Songs =
    [
        "Děkuji", "Děkuji, že vše v rukou máš", "Pána chval duše má", "Svatý", "Svatý, svatý, svatý", "Pane, díky",
        "Moc, čest a sláva", "Zachránce vzácný", "Slávou nebe", "Slávou země",
    ];

    [Theory]
    [InlineData("Dekuji, Zachránce vzácný", "Děkuji|Zachránce vzácný")]
    [InlineData("Zachránce vzácný, Děkuji, že vše v rukou máš", "Zachránce vzácný|Děkuji, že vše v rukou máš")]
    [InlineData("Pane díky; Moc, čest a sláva", "Pane, díky|Moc, čest a sláva")]
    [InlineData("Pána chval", "Pána chval duše má")]
    [InlineData("Svatý (Lift up)", "Svatý")]
    [InlineData("Záchrance vzácnýý", "Zachránce vzácný")]
    public void Titles_are_recognised_despite_commas_shortening_and_typos(string cell, string expected)
    {
        var result = Parse(cell);

        Assert.Equal(expected.Split('|'), result.Titles);
        Assert.Empty(result.Unknown);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("Úplně jiná píseň")]
    [InlineData("Slávou")] // dvě písně začínají stejně – nehádáme
    public void Unclear_title_is_reported_not_guessed(string cell)
    {
        var result = Parse(cell);

        Assert.Empty(result.Titles);
        Assert.Equal([cell], result.Unknown);
    }

    private static (List<string> Titles, IReadOnlyList<string> Unknown) Parse(string cell)
    {
        var songs = Songs.Select(name => (Id: Guid.CreateVersion7(), Name: name)).ToList();
        var result = new SongTitleMatcher(songs).ParseCell(cell);
        return ([.. result.SongIds.Select(id => songs.Single(s => s.Id == id).Name)], result.Unknown);
    }
}
