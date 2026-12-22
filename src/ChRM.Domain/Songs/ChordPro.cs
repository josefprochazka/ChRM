using System.Globalization;
using System.Text.RegularExpressions;

namespace ChRM.Domain.Songs;

/// <summary>
/// Text písně ve formátu ChordPro: akord v hranaté závorce přímo před slabikou („[G]Ať pože[D]hnán“),
/// části písně jako „{c: Sloka 1}“. Akordy jsou vždy v zápisu <see cref="ChordNotation"/>, takže z textů
/// půjde časem vygenerovat zpěvník bez dalšího čištění.
/// </summary>
public static partial class ChordPro
{
    /// <summary>Sjednotí zápis akordů a konce řádků. Co akord není („[jen poprvé]“), nechá být.</summary>
    public static string? Normalize(string? text, bool englishB = false)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var unified = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Replace('\u00a0', ' ');
        unified = BracketRegex().Replace(unified, match =>
            ChordNotation.Normalize(match.Groups[1].Value.Trim().TrimStart('*'), englishB) is { } chord ? $"[{chord}]" : match.Value);
        return string.Join('\n', unified.Split('\n').Select(line => line.TrimEnd())).Trim('\n');
    }

    /// <summary>Načte soubor .cho/.pro (např. export ze SongBooku na iPadu): hlavičky zvlášť, text a akordy sjednocené.</summary>
    public static ChordProFile Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        string? title = null, subtitle = null, artist = null, key = null;
        var body = new List<string>();
        foreach (var line in content.TrimStart('\ufeff').ReplaceLineEndings("\n").Split('\n'))
        {
            var directive = DirectiveRegex().Match(line);
            var value = directive.Groups["value"].Value.Trim();
            switch (directive.Success ? directive.Groups["name"].Value.ToLowerInvariant() : null)
            {
                case "title" or "t":
                    title ??= value;
                    break;
                case "subtitle" or "st":
                    subtitle ??= value;
                    break;
                case "artist" or "composer":
                    artist ??= value;
                    break;
                case "key":
                    key ??= value;
                    break;
                case "c" or "comment":
                    body.Add($"{{c: {SectionLabel(value)}}}");
                    break;
                default:
                    body.Add(line);
                    break;
            }
        }

        var text = string.Join('\n', NumberVerses(body));
        var chords = BracketRegex().Matches(text).Select(m => m.Groups[1].Value.Trim().TrimStart('*'));
        var englishB = ChordNotation.IsEnglishB(chords, key);
        var normalizedKey = string.IsNullOrWhiteSpace(key) ? null : ChordNotation.Normalize(key, englishB) ?? key;
        return new ChordProFile(
            NullIfEmpty(title), NullIfEmpty(subtitle), NullIfEmpty(artist), normalizedKey, Normalize(text, englishB));
    }

    /// <summary>„V1“, „1.Verse“, „Verse 1“ → „Sloka 1“; „Chorus“ → „Refrén“. Neznámé popisky nechá.</summary>
    internal static string SectionLabel(string label)
    {
        var match = SectionRegex().Match(label);
        if (!match.Success)
        {
            return label;
        }

        var name = match.Groups["name"].Value.ToLowerInvariant() switch
        {
            "v" or "verse" => "Sloka",
            "c" or "chorus" or "refrain" => "Refrén",
            "pre-chorus" or "prechorus" => "Předrefrén",
            "interlude" => "Mezihra",
            var other => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(other),
        };
        var number = match.Groups["before"].Success ? match.Groups["before"].Value : match.Groups["after"].Value;
        return number.Length == 0 ? name : $"{name} {number}";
    }

    /// <summary>Když je v písni víc slok jen s popiskem „Sloka“, očísluje je.</summary>
    private static IEnumerable<string> NumberVerses(List<string> lines)
    {
        const string plain = "{c: Sloka}";
        var number = lines.Count(l => l == plain) > 1 && !lines.Any(l => l.StartsWith("{c: Sloka ", StringComparison.Ordinal)) ? 1 : 0;
        return lines.Select(line => line == plain && number > 0 ? $"{{c: Sloka {number++}}}" : line);
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    [GeneratedRegex(@"\[([^\[\]\n]*)\]", RegexOptions.CultureInvariant)]
    private static partial Regex BracketRegex();

    [GeneratedRegex(@"^\s*\{\s*(?<name>[A-Za-z_]+)\s*:(?<value>[^}]*)\}\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectiveRegex();

    [GeneratedRegex(
        @"^(?:(?<before>[0-9A-B])\.\s*)?(?<name>pre-?chorus|chorus|refrain|verse|interlude|intro|outro|bridge|v|c)\s*(?<after>[0-9]*)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SectionRegex();
}

/// <summary>Obsah jednoho ChordPro souboru.</summary>
public sealed record ChordProFile(string? Title, string? Subtitle, string? Artist, string? Key, string? Lyrics);
