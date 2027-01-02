using ChRM.Domain.Bible;
using FluentValidation;

namespace ChRM.Application.Bible;

public sealed record BibleBookDto(string Id, string Name, string Abbreviation, bool IsNewTestament, int Chapters);

public sealed record PlanWeekDto(int Number, DateOnly From, DateOnly To, IReadOnlyList<PlanDayDto> Days);

public sealed record PlanDayDto(DateOnly Date, IReadOnlyList<string> NewTestament, IReadOnlyList<string> OldTestament);

/// <summary>Plán na rok i s tím, co už mám přečtené (kapitoly jako „MAT.5“).</summary>
public sealed record ReadingPlanDto(string Translation, int Year, int CurrentYear, int CurrentWeek, IReadOnlyList<PlanWeekDto> Weeks, IReadOnlyList<string> Read);

/// <param name="Translation">Bible, ve které číslování kapitol platí; prázdné = Bible21.</param>
public sealed record MarkReadRequest(int Year, IReadOnlyList<string> Chapters, bool Read, string? Translation = null);

/// <summary>Zvolená Bible a naposledy otevřená kapitola; prázdné, dokud si člověk nic nevybral.</summary>
public sealed record BibleBookmarkDto(string? Translation, string? LastChapter, bool ByWeek = false);

/// <param name="LastChapter">Prázdné = nechat, kde byl (mění se jen Bible).</param>
public sealed record MoveBookmarkRequest(string Translation, string? LastChapter = null, bool? ByWeek = null);

/// <param name="Source">Verš je výjimečně z jiného překladu než zbytek kapitoly.</param>
public sealed record BibleVerseDto(int Number, string Text, string? Source = null);

public sealed record BibleChapterDto(string Chapter, string Label, string Translation, IReadOnlyList<BibleVerseDto> Verses, IReadOnlyList<string> Notes);

/// <param name="Source">own = vlastní klíč, shared = společný klíč, none = komentáře zatím nejdou.</param>
/// <param name="RemainingToday">Kolik komentářů dnes zbývá se společným klíčem.</param>
public sealed record CommentKeyDto(string Source, string? Provider, int? RemainingToday);

/// <param name="Passages">Úseky „JHN.3“ nebo „JHN.3:16-18“, anebo jediná celá kniha „JHN“ (úvod do knihy).</param>
/// <param name="Again">Napsat znovu, i když stejný komentář už mám.</param>
public sealed record WriteCommentRequest(IReadOnlyList<string> Passages, string Translation, string Length, string? Focus, bool Again = false);

/// <param name="Existing">Komentář už byl uložený, AI se neptalo (nic to nestálo).</param>
public sealed record BibleCommentDto(
    Guid Id, string Label, IReadOnlyList<string> Passages, string Translation, string Length, string? Focus, string Text, string Provider, DateTimeOffset CreatedAt, bool Existing = false);

public static class BibleOptions
{
    /// <summary>Vejde se i celý týden čtecího plánu (kolem 23 kapitol).</summary>
    public const int MaxPassages = 30;

    /// <summary>Kolik komentářů denně si člověk napíše se společným klíčem.</summary>
    public const int SharedKeyDailyLimit = 10;

    /// <summary>Krátký a dlouhý. Dřív bylo i „one“ a „short“, uložené komentáře je mít můžou.</summary>
    public static IReadOnlyList<string> Lengths { get; } = ["para", "detail"];
}

internal sealed class MarkReadRequestValidator : AbstractValidator<MarkReadRequest>
{
    public MarkReadRequestValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(2020, 2100);
        RuleFor(x => x.Chapters).NotEmpty().Must(c => c is { Count: <= 1200 });
        RuleForEach(x => x.Chapters).Must(c => ChapterRef.TryParse(c, out _)).WithMessage(_ => L.T("Neznámá kapitola.", "Unknown chapter."));
        RuleFor(x => x.Translation).Must(t => t is null || BibleVersions.Find(t) is not null);
    }
}

internal sealed class WriteCommentRequestValidator : AbstractValidator<WriteCommentRequest>
{
    public WriteCommentRequestValidator()
    {
        RuleFor(x => x.Passages).NotEmpty().WithMessage(_ => L.T("Vyber, k čemu chceš komentář.", "Choose what to comment on."))
            .Must(p => p is null || p.Count <= BibleOptions.MaxPassages)
            .WithMessage(_ => L.T($"Najednou jde nejvýš {BibleOptions.MaxPassages} kapitol.", $"At most {BibleOptions.MaxPassages} chapters at once."));
        RuleForEach(x => x.Passages).Must((request, p) => BiblePassage.Parse(p) is not null || (request.Passages.Count == 1 && p is not null && BibleBooks.Find(p) is not null)).WithMessage(_ => L.T("Neznámé místo v Bibli.", "Unknown Bible passage."));
        RuleFor(x => x.Translation).Must(t => BibleVersions.Find(t) is not null);
        RuleFor(x => x.Length).Must(l => BibleOptions.Lengths.Contains(l));
        RuleFor(x => x.Focus).MaximumLength(BibleComment.FocusMaxLength);
    }
}

public interface IBibleRepository
{
    Task<BibleBookmark?> FindBookmarkAsync(Guid userId, CancellationToken cancellationToken);

    Task SaveBookmarkAsync(BibleBookmark bookmark, CancellationToken cancellationToken);

    /// <summary>Přečtené kousky (<see cref="BibleVersion.PiecesOf"/>).</summary>
    Task<IReadOnlyList<string>> ListReadAsync(Guid userId, int year, CancellationToken cancellationToken);

    Task MarkReadAsync(Guid userId, int year, IReadOnlyList<string> pieces, DateTimeOffset now, CancellationToken cancellationToken);

    Task MarkUnreadAsync(Guid userId, int year, IReadOnlyList<string> pieces, CancellationToken cancellationToken);

    Task<IReadOnlyList<BibleComment>> ListCommentsAsync(Guid userId, CancellationToken cancellationToken);

    Task<BibleComment?> FindSameCommentAsync(
        Guid userId, string passages, string translation, string length, string language, string? focus, CancellationToken cancellationToken);

    Task<int> CountSharedKeyCommentsAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken);

    Task AddCommentAsync(BibleComment comment, CancellationToken cancellationToken);

    Task DeleteCommentAsync(Guid userId, Guid id, DateTimeOffset limitSince, CancellationToken cancellationToken);
}

/// <summary>Zdroj biblického textu (veřejné API bez klíče).</summary>
public interface IBibleTextSource
{
    /// <summary>Verše kapitoly pod čísly, která mají ve zvolené Bibli.</summary>
    Task<IReadOnlyList<BibleVerseDto>> GetChapterAsync(BibleVersion version, ChapterRef chapter, CancellationToken cancellationToken);
}

/// <summary>Klíč, kterým se komentář napíše. Nikdy neopouští server.</summary>
public sealed record AiKeyChoice(string Provider, string Key, bool IsShared);

public interface IAiKeyStore
{
    /// <summary>Vlastní klíč člověka, jinak společný (když ho správce platformy nabídl), jinak null.</summary>
    Task<AiKeyChoice?> FindAsync(Guid userId, CancellationToken cancellationToken);
}

public interface IAiCommentator
{
    /// <summary>Vrátí text od AI; když to nejde, vyhodí srozumitelnou <see cref="DomainException"/>.</summary>
    Task<string> WriteAsync(AiKeyChoice key, string system, string prompt, CancellationToken cancellationToken);
}
