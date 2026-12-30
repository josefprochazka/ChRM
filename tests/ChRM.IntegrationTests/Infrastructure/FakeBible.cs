using System.Collections.Concurrent;
using ChRM.Application.Bible;
using ChRM.Domain.Bible;

namespace ChRM.IntegrationTests.Infrastructure;

/// <summary>Testy nechodí na internet: text Bible je vymyšlený a „AI“ jen zaznamená, co dostala.</summary>
internal sealed class FakeBibleText : IBibleTextSource
{
    public Task<IReadOnlyList<BibleVerseDto>> GetChapterAsync(BibleVersion version, ChapterRef chapter, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<BibleVerseDto>>([.. Enumerable.Range(1, version.LastVerse(chapter)!.Value)
            // Mt 17,21 v textu Bible21 opravdu není.
            .Where(n => !(version == BibleVersions.Bible21 && chapter.ToString() == "MAT.17" && n == 21))
            .Select(n => new BibleVerseDto(n, $"{chapter} verš {n}"))]);
}

public sealed class FakeAi : IAiCommentator
{
    public ConcurrentBag<(string UserKey, string Prompt)> Prompts { get; } = [];

    public Task<string> WriteAsync(AiKeyChoice key, string system, string prompt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);
        Prompts.Add((key.Key, prompt));
        return Task.FromResult("### Komentář\n\nText **komentáře**.");
    }
}
