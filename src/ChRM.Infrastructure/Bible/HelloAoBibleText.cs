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
    public async Task<IReadOnlyList<BibleVerseDto>> GetChapterAsync(BibleVersion version, ChapterRef chapter, CancellationToken cancellationToken)
    {
        if (version != BibleVersions.Csp)
        {
            return await ReadAsync(version.Id, chapter, cancellationToken);
        }

        // ČSP: text je z Bible21, ale pod čísly, která má verš v ČSP.
        var main = await ReadAsync(BibleVersions.Bible21.Id, chapter, cancellationToken);
        var verses = new List<BibleVerseDto>();
        for (var number = 1; number <= version.LastVerse(chapter); number++)
        {
            var (translation, sources) = CspText.SourceOf(chapter, number);
            var texts = new List<string>();
            foreach (var (from, verse) in sources)
            {
                var source = translation == BibleVersions.Bible21.Id && from == chapter ? main : await ReadAsync(translation, from, cancellationToken);
                texts.AddRange(source.Where(v => v.Number == verse).Select(v => v.Text));
            }

            if (texts.Count > 0)
            {
                verses.Add(new BibleVerseDto(number, string.Join(' ', texts), translation == BibleVersions.Bible21.Id ? null : BibleVersions.Find(translation)!.Name));
            }
        }

        return verses;
    }

    private async Task<IReadOnlyList<BibleVerseDto>> ReadAsync(string translation, ChapterRef chapter, CancellationToken cancellationToken)
    {
        var key = $"bible:{translation}:{chapter}";
        if (cache.TryGetValue(key, out IReadOnlyList<BibleVerseDto>? cached))
        {
            return cached!;
        }

        IReadOnlyList<BibleVerseDto> verses = await DownloadAsync(translation, chapter.Book, chapter.Chapter, cancellationToken);
        cache.Set(key, verses, TimeSpan.FromHours(6));
        return verses;
    }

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
