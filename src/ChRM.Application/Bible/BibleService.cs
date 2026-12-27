using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Domain.Bible;
using FluentValidation;

namespace ChRM.Application.Bible;

/// <summary>Čtecí plán a komentáře k Bibli. Všechno patří k účtu přihlášeného – nikdo jiný to nevidí, ani správce.</summary>
public interface IBibleService
{
    IReadOnlyList<BibleBookDto> ListBooks();

    Task<ReadingPlanDto> GetPlanAsync(int? year, CancellationToken cancellationToken);

    Task MarkAsync(MarkReadRequest request, CancellationToken cancellationToken);

    Task<BibleChapterDto> GetChapterAsync(string translation, string chapter, CancellationToken cancellationToken);

    Task<CommentKeyDto> GetKeyAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<BibleCommentDto>> ListCommentsAsync(CancellationToken cancellationToken);

    Task<BibleCommentDto> WriteCommentAsync(WriteCommentRequest request, CancellationToken cancellationToken);

    Task DeleteCommentAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed class BibleService(
    IBibleRepository bible,
    IBibleTextSource texts,
    IAiKeyStore keys,
    IAiCommentator ai,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<MarkReadRequest> markValidator,
    IValidator<WriteCommentRequest> commentValidator) : IBibleService
{
    public IReadOnlyList<BibleBookDto> ListBooks() =>
        [.. BibleBooks.All.Select(b => new BibleBookDto(b.Id, b.Name, b.Abbreviation, b.IsNewTestament, b.Chapters))];

    public async Task<ReadingPlanDto> GetPlanAsync(int? year, CancellationToken cancellationToken)
    {
        var (currentYear, currentWeek) = ReadingPlan.WeekOf(clock.Today);
        var planYear = year ?? currentYear;
        if (planYear is < 2020 or > 2100)
        {
            throw new NotFoundException(L.T("Čtecí plán", "Reading plan"), planYear);
        }

        var read = await bible.ListReadAsync(currentUser.UserId, planYear, cancellationToken);
        return new ReadingPlanDto(
            planYear,
            currentYear,
            currentWeek,
            [.. ReadingPlan.For(planYear).Select(w => new PlanWeekDto(
                w.Number, w.From, w.To, [.. w.NewTestament.Select(c => c.ToString())], [.. w.OldTestament.Select(c => c.ToString())]))],
            [.. read.Select(c => c.ToString())]);
    }

    public async Task MarkAsync(MarkReadRequest request, CancellationToken cancellationToken)
    {
        await markValidator.ValidateAndThrowAsync(request, cancellationToken);
        var chapters = request.Chapters.Select(c => ChapterRef.TryParse(c, out var chapter) ? chapter : default).Distinct().ToList();
        if (request.Read)
        {
            await bible.MarkReadAsync(currentUser.UserId, request.Year, chapters, clock.Now, cancellationToken);
        }
        else
        {
            await bible.MarkUnreadAsync(currentUser.UserId, request.Year, chapters, cancellationToken);
        }
    }

    public async Task<BibleChapterDto> GetChapterAsync(string translation, string chapter, CancellationToken cancellationToken)
    {
        if (!BibleOptions.Translations.Contains(translation) || !ChapterRef.TryParse(chapter, out var reference))
        {
            throw new NotFoundException(L.T("Kapitola", "Chapter"), chapter);
        }

        return new BibleChapterDto(
            chapter, new BiblePassage(reference, []).Label, translation, await texts.GetChapterAsync(translation, reference, cancellationToken));
    }

    public async Task<CommentKeyDto> GetKeyAsync(CancellationToken cancellationToken) =>
        await keys.FindAsync(currentUser.UserId, cancellationToken) switch
        {
            null => new CommentKeyDto("none", null, null),
            { IsShared: false } own => new CommentKeyDto("own", own.Provider, null),
            var shared => new CommentKeyDto("shared", shared.Provider, await RemainingAsync(cancellationToken)),
        };

    public async Task<IReadOnlyList<BibleCommentDto>> ListCommentsAsync(CancellationToken cancellationToken) =>
        [.. (await bible.ListCommentsAsync(currentUser.UserId, cancellationToken)).Select(c => ToDto(c))];

    public async Task<BibleCommentDto> WriteCommentAsync(WriteCommentRequest request, CancellationToken cancellationToken)
    {
        await commentValidator.ValidateAndThrowAsync(request, cancellationToken);
        var passages = request.Passages.Select(p => BiblePassage.Parse(p)!).DistinctBy(p => p.Code).ToList();
        var codes = string.Join(';', passages.Select(p => p.Code));
        var language = L.T("cs", "en");
        var focus = string.IsNullOrWhiteSpace(request.Focus) ? null : request.Focus.Trim();
        if (codes.Length > BibleComment.PassagesMaxLength)
        {
            throw new DomainException(L.T("Výběr je moc složitý, vyber méně míst.", "The selection is too complex, choose fewer passages."));
        }

        if (!request.Again && await bible.FindSameCommentAsync(
                currentUser.UserId, codes, request.Translation, request.Length, language, focus, cancellationToken) is { } same)
        {
            return ToDto(same, existing: true);
        }

        var key = await keys.FindAsync(currentUser.UserId, cancellationToken)
            ?? throw new DomainException(L.T("Nejdřív si přidej API klíč.", "Add an API key first."));
        if (key.IsShared && await RemainingAsync(cancellationToken) == 0)
        {
            throw new DomainException(L.T(
                "Dnešní komentáře zdarma už máš vyčerpané. Zítra to půjde znovu, nebo si přidej vlastní klíč.",
                "You have used up today's free comments. Try again tomorrow, or add your own key."));
        }

        var parts = new List<(string, IEnumerable<BibleVerseDto>)>();
        foreach (var passage in passages)
        {
            var verses = await texts.GetChapterAsync(request.Translation, passage.Chapter, cancellationToken);
            parts.Add((passage.Label, passage.Verses.Count == 0 ? verses : verses.Where(v => passage.Verses.Contains(v.Number))));
        }

        var prompt = CommentPrompt.User(Label(passages), parts, request.Length, focus);
        var text = await ai.WriteAsync(key, CommentPrompt.System(L.IsEnglish), prompt, cancellationToken);
        var comment = BibleComment.Create(
            currentUser.UserId, codes, request.Translation, request.Length, language, focus, text, key.Provider, key.IsShared, clock.Now);

        // Odpověď už je zaplacená → uložit, i kdyby člověk mezitím stránku zavřel.
        await bible.AddCommentAsync(comment, CancellationToken.None);
        return ToDto(comment);
    }

    public Task DeleteCommentAsync(Guid id, CancellationToken cancellationToken) => bible.DeleteCommentAsync(currentUser.UserId, id, clock.Now.AddDays(-1), cancellationToken);

    private async Task<int> RemainingAsync(CancellationToken cancellationToken) =>
        Math.Max(0, BibleOptions.SharedKeyDailyLimit - await bible.CountSharedKeyCommentsAsync(currentUser.UserId, clock.Now.AddDays(-1), cancellationToken));

    private static string Label(IEnumerable<BiblePassage> passages) => string.Join("; ", passages.Select(p => p.Label));

    private static BibleCommentDto ToDto(BibleComment comment, bool existing = false)
    {
        var codes = comment.Passages.Split(';');
        return new BibleCommentDto(
            comment.Id, Label(codes.Select(c => BiblePassage.Parse(c)).OfType<BiblePassage>()), codes, comment.Translation, comment.Length,
            comment.Focus, comment.Text, comment.Provider, comment.CreatedAt, existing);
    }
}
