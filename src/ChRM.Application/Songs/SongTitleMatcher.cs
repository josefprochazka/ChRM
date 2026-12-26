using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ChRM.Application.Songs;

/// <summary>
/// Pozná písně zapsané v buňce sheetu („Pána chval, Svatý (Lift up)“) podle zpěvníku. Snese chybějící diakritiku,
/// zkrácený název i drobný překlep. Co není jednoznačné, nehádá a vrátí jako nepoznané.
/// </summary>
internal sealed partial class SongTitleMatcher
{
    private const int MinPrefixLength = 5;
    private const int MaxJoinedParts = 4;

    private readonly List<(string Key, Guid Id)> _songs;
    private readonly Dictionary<string, Guid> _exact = new(StringComparer.Ordinal);

    public SongTitleMatcher(IEnumerable<(Guid Id, string Name)> songs)
    {
        ArgumentNullException.ThrowIfNull(songs);
        _songs = [.. songs.Select(s => (Key(s.Name), s.Id)).Where(s => s.Item1.Length > 0)];
        foreach (var (key, id) in _songs)
        {
            _exact.TryAdd(key, id);
        }
    }

    public sealed record Result(IReadOnlyList<Guid> SongIds, IReadOnlyList<string> Unknown);

    public Result ParseCell(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        var parts = Brackets().Replace(raw, " ")
            .Split([',', ';', '\n', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => Key(p).Length > 0)
            .ToList();
        var ids = new List<Guid>();
        var unknown = new List<string>();
        for (var i = 0; i < parts.Count; i++)
        {
            // Název může sám obsahovat čárku („Děkuji, že vše v rukou máš“) – nejdřív zkusit delší spojení.
            var joined = 0;
            for (var length = Math.Min(MaxJoinedParts, parts.Count - i); length > 1 && joined == 0; length--)
            {
                if (_exact.TryGetValue(Key(string.Concat(parts.Skip(i).Take(length))), out var id))
                {
                    ids.Add(id);
                    joined = length;
                }
            }

            if (joined > 0)
            {
                i += joined - 1;
            }
            else if (Find(parts[i]) is { } single)
            {
                ids.Add(single);
            }
            else
            {
                unknown.Add(parts[i]);
            }
        }

        return new Result(ids, unknown);
    }

    private Guid? Find(string title)
    {
        var key = Key(title);
        if (_exact.TryGetValue(key, out var exact))
        {
            return exact;
        }

        if (key.Length >= MinPrefixLength)
        {
            var byPrefix = _songs.Where(s => s.Key.StartsWith(key, StringComparison.Ordinal)).Take(2).ToList();
            if (byPrefix.Count > 0)
            {
                return byPrefix.Count == 1 ? byPrefix[0].Id : null;
            }
        }

        var tolerance = key.Length >= 10 ? 2 : key.Length >= 6 ? 1 : 0;
        var close = _songs
            .Where(s => Math.Abs(s.Key.Length - key.Length) <= tolerance)
            .Select(s => (s.Id, Distance: TextDistance.Between(s.Key, key)))
            .Where(s => s.Distance <= tolerance)
            .OrderBy(s => s.Distance)
            .Take(2)
            .ToList();
        return close.Count == 0 || (close.Count == 2 && close[0].Distance == close[1].Distance) ? null : close[0].Id;
    }

    private static string Key(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var ch in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
            }
        }

        return builder.ToString();
    }

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Brackets();
}

/// <summary>Kolik písmen je potřeba změnit, aby se z jednoho textu stal druhý (Levenshtein).</summary>
internal static class TextDistance
{
    public static int Between(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                current[j] = Math.Min(
                    Math.Min(current[j - 1], previous[j]) + 1,
                    previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            }

            previous = current;
        }

        return previous[b.Length];
    }
}
