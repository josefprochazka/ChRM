using ChRM.Domain.Common;

namespace ChRM.Domain.Bible;

/// <summary>Přečtená kapitola v čtecím plánu daného roku. Patří k účtu, ne ke kostelu – nikdo jiný ji nevidí.</summary>
public sealed class BibleReading
{
    private BibleReading()
    {
    }

    public Guid UserId { get; private set; }

    public int Year { get; private set; }

    public string Book { get; private set; } = null!;

    public int Chapter { get; private set; }

    public DateTimeOffset ReadAt { get; private set; }

    public static BibleReading Create(Guid userId, int year, ChapterRef chapter, DateTimeOffset now) =>
        new() { UserId = userId, Year = year, Book = chapter.Book, Chapter = chapter.Chapter, ReadAt = now };
}

/// <summary>Komentář od AI. Ukládá se, ať se za stejný dotaz neplatí dvakrát. Vidí ho jen ten, kdo si ho vyžádal.</summary>
public sealed class BibleComment : Entity
{
    public const int PassagesMaxLength = 1000;
    public const int FocusMaxLength = 300;

    private BibleComment()
    {
    }

    public Guid UserId { get; private set; }

    /// <summary>Úseky oddělené středníkem (<see cref="BiblePassage.Code"/>).</summary>
    public string Passages { get; private set; } = null!;

    public string Translation { get; private set; } = null!;

    public string Length { get; private set; } = null!;

    public string Language { get; private set; } = null!;

    public string? Focus { get; private set; }

    public string Text { get; private set; } = null!;

    public string Provider { get; private set; } = null!;

    /// <summary>Napsáno společným klíčem – počítá se do denního limitu.</summary>
    public bool WithSharedKey { get; private set; }

    /// <summary>Smazaný komentář ze společného klíče: obsah je pryč, řádek den zůstane kvůli limitu.</summary>
    public bool IsDeleted { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static BibleComment Create(
        Guid userId, string passages, string translation, string length, string language, string? focus, string text, string provider, bool withSharedKey, DateTimeOffset now) =>
        new()
        {
            UserId = userId,
            Passages = passages,
            Translation = translation,
            Length = length,
            Language = language,
            Focus = focus,
            Text = text,
            Provider = provider,
            WithSharedKey = withSharedKey,
            CreatedAt = now,
        };
}
