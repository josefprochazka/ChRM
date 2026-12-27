using System.Globalization;
using System.Text;
using ChRM.Domain.Common;

namespace ChRM.Domain.Songs;

/// <summary>Píseň ve zpěvníku kostela. Název je v kostele jedinečný (bez ohledu na velikost písmen a diakritiku).</summary>
public sealed class Song : OrganizationScopedEntity
{
    public const int NameMaxLength = 200;
    public const int AuthorMaxLength = 200;
    public const int KeyMaxLength = 20;
    public const int LinkMaxLength = 500;
    public const int NoteMaxLength = 2000;
    public const int LyricsMaxLength = 20000;

    private Song()
    {
    }

    public string Name { get; private set; } = null!;

    /// <summary>Název bez diakritiky a malými písmeny – pro hledání a kontrolu duplicit.</summary>
    public string NormalizedName { get; private set; } = null!;

    public string? Author { get; private set; }

    /// <summary>Tónina (např. „G“, „Ami“).</summary>
    public string? Key { get; private set; }

    /// <summary>Odkaz na nahrávku nebo akordy.</summary>
    public string? Link { get; private set; }

    public string? Note { get; private set; }

    /// <summary>Text s akordy ve formátu ChordPro, akordy v jednotném zápisu (viz <see cref="ChordPro"/>).</summary>
    public string? Lyrics { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Vyřazená píseň – nenabízí se, historie zůstává.</summary>
    public DateTimeOffset? ArchivedAt { get; private set; }

    /// <summary>Píseň, která se nemá hrát. Vidí to jen hudebníci, starší, vikář a správce.</summary>
    public bool IsBanned { get; private set; }

    public static Song Create(string name, DateTimeOffset now)
    {
        var song = new Song { CreatedAt = now };
        song.Rename(name);
        return song;
    }

    public void Rename(string name)
    {
        Name = Guard.Required(name, NameMaxLength, L.T("Název písně", "Song name"));
        NormalizedName = NormalizeName(Name);
    }

    public void SetDetails(string? author, string? key, string? link, string? note, string? lyrics)
    {
        Author = Guard.Optional(author, AuthorMaxLength, L.T("Autor", "Author"));
        Key = Guard.Optional(key is null ? null : ChordNotation.Normalize(key) ?? key, KeyMaxLength, L.T("Tónina", "Key"));
        Link = Guard.Optional(link, LinkMaxLength, L.T("Odkaz", "Link"));
        Note = Guard.Optional(note, NoteMaxLength, L.T("Poznámka", "Note"));
        Lyrics = Guard.Optional(ChordPro.Normalize(lyrics), LyricsMaxLength, L.T("Text", "Lyrics"));
    }

    /// <summary>Doplní z importu jen to, co v appce chybí – nic nepřepisuje.</summary>
    public void FillMissing(ChordProFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        SetDetails(
            Author ?? file.Artist,
            Key ?? file.Key,
            Link,
            Note ?? (file.Subtitle is null ? null : L.T($"Originál: {file.Subtitle}", $"Original: {file.Subtitle}")),
            Lyrics ?? file.Lyrics);
    }

    public void SetBanned(bool banned) => IsBanned = banned;

    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore() => ArchivedAt = null;

    /// <summary>Volnější klíč pro párování importu: navíc bez interpunkce („Hle, náš Bůh“ = „Hle náš Bůh“).</summary>
    public static string MatchKey(string name) =>
        string.Join(' ', new string([.. NormalizeName(name).Select(c => char.IsLetterOrDigit(c) ? c : ' ')])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>„Ať požehnán je Bůh“ → „at pozehnan je buh“ (pro duplicity a hledání).</summary>
    public static string NormalizeName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var decomposed = name.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastWasSpace = false;
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                }

                lastWasSpace = true;
                continue;
            }

            builder.Append(char.ToLowerInvariant(ch));
            lastWasSpace = false;
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}

/// <summary>Píseň zazněla v daný den (neděle, akce). Jeden den = nejvýš jednou.</summary>
public sealed class SongPlay : OrganizationScopedEntity
{
    private SongPlay()
    {
    }

    public Guid SongId { get; private set; }

    public DateOnly PlayedOn { get; private set; }

    /// <summary>Kolikátá píseň toho dne to byla (od 1). 0 = pořadí neznáme (starší zápisy).</summary>
    public int Position { get; private set; }

    public static SongPlay Create(Guid songId, DateOnly playedOn, int position) =>
        new() { SongId = songId, PlayedOn = playedOn, Position = position };

    public void MoveTo(int position) => Position = position;

    /// <summary>Zápisy dne v pořadí, jak se zpívaly; neznámé pořadí (0) až na konec.</summary>
    public static List<SongPlay> InOrder(IEnumerable<SongPlay> plays) =>
        [.. plays.OrderBy(p => p.Position == 0 ? int.MaxValue : p.Position).ThenBy(p => p.Id)];
}
