using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Domain.Bible;
using FluentValidation;

namespace ChRM.Application.Bible;

/// <summary>Čtecí plán a komentáře k Bibli. Všechno patří k účtu přihlášeného – nikdo jiný to nevidí, ani správce.</summary>
public interface IBibleService
{
    IReadOnlyList<BibleBookDto> ListBooks(string? translation);

    Task<BibleBookmarkDto> GetBookmarkAsync(CancellationToken cancellationToken);

    Task<BibleBookmarkDto> MoveBookmarkAsync(MoveBookmarkRequest request, CancellationToken cancellationToken);

    Task<ReadingPlanDto> GetPlanAsync(int? year, string? translation, CancellationToken cancellationToken);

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
    public IReadOnlyList<BibleBookDto> ListBooks(string? translation)
    {
        var version = Version(translation);
        return [.. BibleBooks.All.Select(b => new BibleBookDto(b.Id, b.Name, b.Abbreviation, b.IsNewTestament, version.ChaptersOf(b.Id)))];
    }

    public async Task<BibleBookmarkDto> GetBookmarkAsync(CancellationToken cancellationToken)
    {
        var bookmark = await bible.FindBookmarkAsync(currentUser.UserId, cancellationToken);
        return new BibleBookmarkDto(bookmark?.Translation, bookmark?.LastChapter, bookmark?.ByWeek ?? false);
    }

    public async Task<BibleBookmarkDto> MoveBookmarkAsync(MoveBookmarkRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var version = Version(request.Translation);
        ChapterRef? chapter = null;
        if (request.LastChapter is not null)
        {
            chapter = ChapterRef.TryParse(request.LastChapter, out var parsed) && version.Has(parsed)
                ? parsed
                : throw new NotFoundException(L.T("Kapitola", "Chapter"), request.LastChapter);
        }

        var bookmark = await bible.FindBookmarkAsync(currentUser.UserId, cancellationToken) ?? BibleBookmark.Create(currentUser.UserId);
        bookmark.Move(version, chapter, clock.Now);
        if (request.ByWeek is { } byWeek)
        {
            bookmark.ReadByWeek(byWeek);
        }

        await bible.SaveBookmarkAsync(bookmark, cancellationToken);
        return new BibleBookmarkDto(bookmark.Translation, bookmark.LastChapter, bookmark.ByWeek);
    }

    public async Task<ReadingPlanDto> GetPlanAsync(int? year, string? translation, CancellationToken cancellationToken)
    {
        var version = Version(translation);
        var (currentYear, currentWeek) = ReadingPlan.WeekOf(clock.Today);
        var planYear = year ?? currentYear;
        if (planYear is < 2020 or > 2100)
        {
            throw new NotFoundException(L.T("Čtecí plán", "Reading plan"), planYear);
        }

        var read = (await bible.ListReadAsync(currentUser.UserId, planYear, cancellationToken)).ToHashSet(StringComparer.Ordinal);
        var weeks = ReadingPlan.For(planYear, version);
        return new ReadingPlanDto(
            version.Id,
            planYear,
            currentYear,
            currentWeek,
            [.. weeks.Select(w => new PlanWeekDto(
                w.Number, w.From, w.To, [.. w.Days.Select(d => new PlanDayDto(
                    d.Date, [.. d.NewTestament.Select(c => c.ToString())], [.. d.OldTestament.Select(c => c.ToString())]))]))],
            [.. weeks.SelectMany(w => w.NewTestament.Concat(w.OldTestament)).Where(c => version.PiecesOf(c).All(read.Contains)).Select(c => c.ToString())]);
    }

    public async Task MarkAsync(MarkReadRequest request, CancellationToken cancellationToken)
    {
        await markValidator.ValidateAndThrowAsync(request, cancellationToken);
        var version = Version(request.Translation);
        var chapters = request.Chapters.Select(c => ChapterRef.TryParse(c, out var chapter) ? chapter : default).Distinct().ToList();
        if (chapters.Find(c => !version.Has(c)) is { Book: not null } unknown)
        {
            throw new NotFoundException(L.T("Kapitola", "Chapter"), unknown);
        }

        var pieces = chapters.SelectMany(version.PiecesOf).Distinct().ToList();
        if (request.Read)
        {
            await bible.MarkReadAsync(currentUser.UserId, request.Year, pieces, clock.Now, cancellationToken);
        }
        else
        {
            await bible.MarkUnreadAsync(currentUser.UserId, request.Year, pieces, cancellationToken);
        }
    }

    public async Task<BibleChapterDto> GetChapterAsync(string translation, string chapter, CancellationToken cancellationToken)
    {
        var version = Version(translation);
        if (!ChapterRef.TryParse(chapter, out var reference) || !version.Has(reference))
        {
            throw new NotFoundException(L.T("Kapitola", "Chapter"), chapter);
        }

        return new BibleChapterDto(
            chapter, new BiblePassage(reference, []).Label, translation, await texts.GetChapterAsync(version, reference, cancellationToken), NumberingNotes.For(version, reference));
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
        var book = request.Passages.Count == 1 ? BibleBooks.Find(request.Passages[0]) : null;
        var passages = book is null ? request.Passages.Select(p => BiblePassage.Parse(p)!).DistinctBy(p => p.Code).ToList() : [];
        var version = Version(request.Translation);
        if (passages.Find(p => !p.IsIn(version)) is { } outside)
        {
            throw NotInBible(outside, version);
        }

        var codes = book?.Id ?? string.Join(';', passages.Select(p => p.Code));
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
            var verses = await texts.GetChapterAsync(version, passage.Chapter, cancellationToken);
            var chosen = passage.Verses.Count == 0 ? verses : [.. verses.Where(v => passage.Verses.Contains(v.Number))];

            // Do AI smí jít jen přesně to, co člověk vybral – když verš v textu není, radši neposlat nic.
            if (chosen.Count == 0 || chosen.Count < passage.Verses.Count)
            {
                throw NotInBible(passage, version);
            }

            parts.Add((passage.Label, chosen));
        }

        var prompt = book is null
            ? CommentPrompt.User(version.Name, BiblePassage.LabelOf(passages), parts, request.Length, focus)
            : CommentPrompt.Book(book.Name, version.Name, request.Length, focus);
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

    private static BibleVersion Version(string? translation) =>
        BibleVersions.Find(translation ?? BibleVersions.Bible21.Id) ?? throw new NotFoundException(L.T("Bible", "Bible"), translation!);

    private static DomainException NotInBible(BiblePassage passage, BibleVersion version) => new(L.T(
        $"{passage.Label} v Bibli {version.Name} celé není. Nic se neodeslalo, vyber verše znovu.",
        $"{passage.Label} is not fully present in {version.Name}. Nothing was sent, choose the verses again."));

    private static BibleCommentDto ToDto(BibleComment comment, bool existing = false)
    {
        var codes = comment.Passages.Split(';');
        return new BibleCommentDto(
            comment.Id, BibleBooks.Find(comment.Passages)?.Name ?? BiblePassage.LabelOf([.. codes.Select(c => BiblePassage.Parse(c)).OfType<BiblePassage>()]), codes, comment.Translation, comment.Length,
            comment.Focus, comment.Text, comment.Provider, comment.CreatedAt, existing);
    }
}
