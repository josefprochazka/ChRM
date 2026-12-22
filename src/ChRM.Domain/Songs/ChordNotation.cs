using System.Text.RegularExpressions;

namespace ChRM.Domain.Songs;

/// <summary>
/// Jednotný zápis akordů v celé appce (zdroj pravdy pro zpěvník):
/// H = H, <b>B = snížené H (hes)</b>, křížky a béčka „#“ a „b“ (F#, Eb), moll „mi“ (Emi, F#mi7), bas za lomítkem (G/H).
/// Z jiných zápisů (Em, e, Fis, Es, hmi…) se při ukládání převádí na tenhle.
/// </summary>
public static partial class ChordNotation
{
    private const string MajorScale = "101011010101";
    private const string MinorScale = "101101011010";

    /// <summary>Akord v jednotném zápisu, nebo null, když to akord není (např. „2x“, „jen poprvé“).</summary>
    /// <param name="raw">Akord, jak ho někdo napsal.</param>
    /// <param name="englishB">True = zdroj píše anglicky (B je naše H, Bb je naše B).</param>
    public static string? Normalize(string raw, bool englishB = false)
    {
        ArgumentNullException.ThrowIfNull(raw);
        var match = ChordRegex().Match(raw.Trim().TrimEnd('-'));
        if (!match.Success)
        {
            return null;
        }

        var letter = match.Groups["root"].Value;
        var suffix = match.Groups["suffix"].Value;
        var minor = MinorRegex().Match(suffix);
        var isMinor = minor.Success || char.IsLower(letter[0]);
        var rest = minor.Success ? suffix[minor.Length..] : suffix;
        var result = Note(letter, match.Groups["acc"].Value, englishB) + (isMinor ? "mi" : "") + rest;
        return match.Groups["bass"].Success
            ? $"{result}/{Note(match.Groups["bass"].Value, match.Groups["bassAcc"].Value, englishB)}"
            : result;
    }

    /// <summary>
    /// Pozná, jestli zdroj myslí „B“ anglicky (= H): když píše i H, je česky; jinak rozhodne,
    /// při kterém čtení akordy lépe sedí do tóniny písně.
    /// </summary>
    public static bool IsEnglishB(IEnumerable<string> rawChords, string? rawKey)
    {
        ArgumentNullException.ThrowIfNull(rawChords);
        var chords = rawChords.ToList();
        if (chords.Any(c => Normalize(c) is { } chord && chord.Contains('H', StringComparison.Ordinal)))
        {
            return false;
        }

        return Fit(chords, rawKey, englishB: true) > Fit(chords, rawKey, englishB: false);
    }

    private static int Fit(List<string> rawChords, string? rawKey, bool englishB)
    {
        var chords = rawChords.Select(c => Normalize(c, englishB)).OfType<string>().ToList();
        var key = (string.IsNullOrWhiteSpace(rawKey) ? null : Normalize(rawKey, englishB)) ?? chords.FirstOrDefault();
        if (key is null)
        {
            return 0;
        }

        var tonic = Pitch(key);
        var scale = IsMinor(key) ? MinorScale : MajorScale;
        int InScale(int pitch) => scale[(pitch - tonic + 12) % 12] == '1' ? 1 : 0;
        return chords.Sum(chord =>
        {
            var root = Pitch(chord);
            var slash = chord.IndexOf('/', StringComparison.Ordinal);
            return InScale(root) + InScale(root + (IsMinor(chord) ? 3 : 4)) + InScale(root + 7)
                + (slash < 0 ? 0 : InScale(Pitch(chord[(slash + 1)..])));
        });
    }

    private static bool IsMinor(string chord) => NormalizedMinorRegex().IsMatch(chord);

    private static int Pitch(string chord)
    {
        var pitch = chord[0] switch { 'C' => 0, 'D' => 2, 'E' => 4, 'F' => 5, 'G' => 7, 'A' => 9, 'B' => 10, _ => 11 };
        var accidental = chord.Length > 1 ? chord[1] switch { '#' => 1, 'b' => -1, _ => 0 } : 0;
        return (pitch + accidental + 12) % 12;
    }

    private static string Note(string letter, string accidental, bool englishB)
    {
        var note = letter.ToUpperInvariant();
        var sign = accidental switch { "" => "", "#" or "is" or "IS" => "#", _ => "b" };
        return note switch
        {
            "B" when sign == "b" => "B",                      // Bb = naše B
            "B" when englishB => $"H{sign}",
            "B" when sign == "#" => "H",
            "H" when sign == "b" => "B",
            _ => note + sign,
        };
    }

    // „Esus4“ je E + sus4, ne Es + us4 – proto „s“ jen když za ním není „us“.
    [GeneratedRegex(
        """^(?<root>[A-Ha-h])(?<acc>#|b|is|IS|es|ES|(?<=[AEae])[sS](?!us))?(?<suffix>(?:maj|min|mi|m|dim|aug|sus|add|[0-9]|[+#()-]|b(?=[0-9]))*)(?:/(?<bass>[A-Ha-h])(?<bassAcc>#|b|is|IS|es|ES|(?<=[AEae])[sS])?)?$""",
        RegexOptions.CultureInvariant)]
    private static partial Regex ChordRegex();

    [GeneratedRegex("^(?:min|mi|m(?!aj))", RegexOptions.CultureInvariant)]
    private static partial Regex MinorRegex();

    [GeneratedRegex("^[A-H][#b]?mi", RegexOptions.CultureInvariant)]
    private static partial Regex NormalizedMinorRegex();
}
