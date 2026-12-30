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

/// <summary>Kde člověk v Bibli skončil a kterou čte – ať na jiném zařízení pokračuje tam, kde přestal.</summary>
public sealed class BibleBookmark
{
    private BibleBookmark()
    {
    }

    public Guid UserId { get; private set; }

    public string Translation { get; private set; } = null!;

    /// <summary>Naposledy otevřená kapitola v číslování zvolené Bible („JHN.3“).</summary>
    public string? LastChapter { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Plán po týdnech; výchozí je po dnech.</summary>
    public bool ByWeek { get; private set; }

    public void ReadByWeek(bool byWeek) => ByWeek = byWeek;

    public static BibleBookmark Create(Guid userId) => new() { UserId = userId };

    public void Move(BibleVersion version, ChapterRef? chapter, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(version);
        if ((chapter ?? (ChapterRef.TryParse(LastChapter, out var last) ? last : null)) is { } current)
        {
            // Po přepnutí Bible kapitola nemusí být (Jóel 4 je v KJV Jóel 3).
            LastChapter = (version.Has(current) ? current : new ChapterRef(current.Book, version.ChaptersOf(current.Book))).ToString();
        }

        Translation = version.Id;
        UpdatedAt = now;
    }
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
