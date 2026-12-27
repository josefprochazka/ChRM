using System.Collections.Concurrent;
using ChRM.Application.Bible;
using ChRM.Domain.Bible;

namespace ChRM.IntegrationTests.Infrastructure;

/// <summary>Testy nechodí na internet: text Bible je vymyšlený a „AI“ jen zaznamená, co dostala.</summary>
internal sealed class FakeBibleText : IBibleTextSource
{
    public Task<IReadOnlyList<BibleVerseDto>> GetChapterAsync(string translation, ChapterRef chapter, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<BibleVerseDto>>([.. Enumerable.Range(1, BibleBooks.Find(chapter.Book)!.Verses[chapter.Chapter - 1])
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
