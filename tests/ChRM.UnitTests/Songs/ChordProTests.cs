using ChRM.Domain.Songs;

namespace ChRM.UnitTests.Songs;

public sealed class ChordProTests
{
    [Theory]
    [InlineData("G", "G")]
    [InlineData("Em", "Emi")]
    [InlineData("e", "Emi")]
    [InlineData("hmi", "Hmi")]
    [InlineData("a7", "Ami7")]
    [InlineData("Emaj7", "Emaj7")]
    [InlineData("gismoll7", null)]
    [InlineData("Fis", "F#")]
    [InlineData("FIS", "F#")]
    [InlineData("Fism", "F#mi")]
    [InlineData("Es", "Eb")]
    [InlineData("As", "Ab")]
    [InlineData("Esus4", "Esus4")]
    [InlineData("Asus2/C#", "Asus2/C#")]
    [InlineData("A/cis", "A/C#")]
    [InlineData("E/Gis", "E/G#")]
    [InlineData("Bb", "B")]
    [InlineData("B", "B")]
    [InlineData("B(add2)", "B(add2)")]
    [InlineData("Dmi-", "Dmi")]
    [InlineData(" C", "C")]
    [InlineData("2x", null)]
    [InlineData("-", null)]
    [InlineData("jen poprvé", null)]
    [InlineData("Ahoj", null)]
    [InlineData("", null)]
    public void Chord_is_unified(string raw, string? expected) => Assert.Equal(expected, ChordNotation.Normalize(raw));

    [Theory]
    [InlineData("Bm7", "Hmi7")]
    [InlineData("B/D#", "H/D#")]
    [InlineData("G/B", "G/H")]
    [InlineData("Bb", "B")]
    public void English_B_is_our_H(string raw, string expected) => Assert.Equal(expected, ChordNotation.Normalize(raw, englishB: true));

    [Theory]
    [InlineData("C", "C B F", false)]             // Můj Bůh je můj štít: B = hes
    [InlineData("F", "F C Dmi7 C/E B", false)]
    [InlineData("C", "B C Dm F", false)]
    [InlineData("G", "Esus4 E C B Em D G", true)] // Křič celá zem: B dur vede do Emi
    [InlineData("D", "Bm D G A", true)]
    [InlineData("C", "C G/B Am F", true)]
    [InlineData("B", "G#m7 Emaj7 D#m7 C#m", true)]
    [InlineData("G", "G H7 B", false)]            // když je tam H, píše se česky
    public void Meaning_of_B_is_recognised_from_the_song(string key, string chords, bool english) =>
        Assert.Equal(english, ChordNotation.IsEnglishB(chords.Split(' '), key));

    [Fact]
    public void Text_is_normalized_and_non_chords_are_kept()
    {
        Assert.Equal("[Emi]Jse[*jen poprvé]m [F#]tu\n\n[C#mi]á", ChordPro.Normalize("\r\n[Em]Jse[*jen poprvé]m [Fis]tu  \r\n\r\n[*C#m]á\r\n"));
        Assert.Null(ChordPro.Normalize("  \n "));
    }

    [Fact]
    public void Normalization_is_stable()
    {
        const string text = "{c: Refrén}\n[Hmi]Já [B]vím [Eb/G]že";

        Assert.Equal(text, ChordPro.Normalize(text));
    }

    [Fact]
    public void File_headers_are_separated_and_sections_unified()
    {
        var file = ChordPro.Parse("""
            {title: Ať požehnán je Bůh}
            {subtitle: Blessed be your name}
            {key: G}

            {c: 1.Verse}
            [G]Ať pože[Bm]hnán
            {c: Chorus}
            [Em]Vše
            {c: Chorus2}
            {c: Bridge 4x}
            """);

        Assert.Equal("Ať požehnán je Bůh", file.Title);
        Assert.Equal("Blessed be your name", file.Subtitle);
        Assert.Null(file.Artist);
        Assert.Equal("G", file.Key);
        Assert.Equal("{c: Sloka 1}\n[G]Ať pože[Hmi]hnán\n{c: Refrén}\n[Emi]Vše\n{c: Refrén 2}\n{c: Bridge 4x}", file.Lyrics);
    }

    [Fact]
    public void Unnumbered_verses_get_numbers() =>
        Assert.Equal("{c: Sloka 1}\na\n{c: Refrén}\n{c: Sloka 2}\nb", ChordPro.Parse("{t: X}\n{c: Verse}\na\n{c: Chorus}\n{c: Verse}\nb").Lyrics);

    [Fact]
    public void Match_key_ignores_punctuation()
    {
        Assert.Equal(Song.MatchKey("Hle, Náš Bůh"), Song.MatchKey("Hle náš Bůh"));
        Assert.Equal(Song.MatchKey("Ty\u00b4s řek"), Song.MatchKey("Ty \u0301s řek"));
    }
}
