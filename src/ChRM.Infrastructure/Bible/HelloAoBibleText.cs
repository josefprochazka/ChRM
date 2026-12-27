using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChRM.Application.Bible;
using ChRM.Domain.Bible;
using Microsoft.Extensions.Caching.Memory;

namespace ChRM.Infrastructure.Bible;

/// <summary>Free Use Bible API (bible.helloao.org) – zdarma a bez klíče. Text se drží v paměti, ať se nestahuje pořád dokola.</summary>
internal sealed partial class HelloAoBibleText(HttpClient http, IMemoryCache cache) : IBibleTextSource
{
    public async Task<IReadOnlyList<BibleVerseDto>> GetChapterAsync(string translation, ChapterRef chapter, CancellationToken cancellationToken)
    {
        var key = $"bible:{translation}:{chapter}";
        if (cache.TryGetValue(key, out IReadOnlyList<BibleVerseDto>? cached))
        {
            return cached!;
        }

        var verses = new List<BibleVerseDto>();
        foreach (var part in Locate(translation, chapter))
        {
            verses.AddRange((await DownloadAsync(translation, chapter.Book, part.Chapter, cancellationToken))
                .Where(v => v.Number >= part.From && v.Number <= part.To)
                .Select(v => v with { Number = v.Number + part.Shift }));
        }

        cache.Set<IReadOnlyList<BibleVerseDto>>(key, verses, TimeSpan.FromHours(6));
        return verses;
    }

    /// <summary>
    /// Joel a Malachiáš mají kapitoly rozdělené jinak: český překlad 21. století má Joela 4 a Malachiáše 3 kapitoly,
    /// Kralická a anglický překlad naopak. Appka počítá podle prvního, tady se to převede.
    /// </summary>
    internal static IReadOnlyList<(int Chapter, int From, int To, int Shift)> Locate(string translation, ChapterRef chapter) =>
        (translation == "ces_bible", chapter.Book, chapter.Chapter) switch
        {
            (false, "JOL", 2) => [(2, 1, 27, 0)],
            (false, "JOL", 3) => [(2, 28, 32, -27)],
            (false, "JOL", 4) => [(3, 1, int.MaxValue, 0)],
            (false, "MAL", 3) => [(3, 1, 18, 0), (4, 1, 6, 18)],
            _ => [(chapter.Chapter, 1, int.MaxValue, 0)],
        };

    private async Task<List<BibleVerseDto>> DownloadAsync(string translation, string book, int chapter, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await http.GetStreamAsync(new Uri($"{translation}/{book}/{chapter}.json", UriKind.Relative), cancellationToken);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return [.. json.RootElement.GetProperty("chapter").GetProperty("content").EnumerateArray()
                .Where(item => item.GetProperty("type").GetString() == "verse")
                .Select(item => new BibleVerseDto(item.GetProperty("number").GetInt32(), Join(item.GetProperty("content"))))
                .Where(verse => verse.Text.Length > 0)];
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException
            || (e is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new DomainException(L.T("Text Bible se teď nepodařilo načíst. Zkus to za chvíli.", "The Bible text could not be loaded. Try again in a moment."));
        }
    }

    /// <summary>Verš je pole textů a objektů {text}; poznámky pod čarou a zlomy řádků se vynechají.</summary>
    private static string Join(JsonElement parts)
    {
        var result = new StringBuilder();
        foreach (var part in parts.EnumerateArray())
        {
            var text = part.ValueKind == JsonValueKind.String ? part.GetString()
                : part.ValueKind == JsonValueKind.Object && part.TryGetProperty("text", out var inner) ? inner.GetString()
                : null;
            if (string.IsNullOrEmpty(text))
            {
                continue;
            }

            if (result.Length > 0 && !ClosingPunctuation().IsMatch(text) && !OpeningPunctuation().IsMatch(result.ToString()))
            {
                result.Append(' ');
            }

            result.Append(text);
        }

        return Whitespace().Replace(result.ToString(), " ").Trim();
    }

    [GeneratedRegex(@"^[”’.,;:!?)\]]")]
    private static partial Regex ClosingPunctuation();

    [GeneratedRegex(@"[“‘„(\[]$")]
    private static partial Regex OpeningPunctuation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
