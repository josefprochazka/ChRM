using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.People;
using ChRM.Application.Push;
using ChRM.Domain.Bible;
using ChRM.Domain.Chat;
using FluentValidation;

namespace ChRM.Application.Chat;

public sealed record ChatMessageDto(Guid Id, string Body, PersonRefDto Author, DateTimeOffset CreatedAt, IReadOnlyList<string> Passages, string? Translation, IReadOnlyList<PersonRefDto> Mentions);

/// <param name="Mentions">Kolik z nepřečtených zpráv označuje mě.</param>
public sealed record UnreadDto(int Count, int Mentions);

public sealed record ChatUnreadDto(UnreadDto Common, UnreadDto Bible);

/// <param name="Until">Čas poslední zprávy, kterou mám na obrazovce.</param>
public sealed record ChatSeenRequest(bool AboutBible, DateTimeOffset Until);

/// <summary>Část chatu, od nejstarší zprávy po nejnovější. <paramref name="HasOlder"/> = před ní jsou ještě další.</summary>
public sealed record ChatPageDto(IReadOnlyList<ChatMessageDto> Messages, bool HasOlder);

public sealed record SendChatMessageRequest(string Body);

/// <param name="Passages">K čemu zpráva je („JHN.3“, „JHN.3:16-18“); prázdné = jen tak.</param>
/// <param name="Translation">V číslování které Bible.</param>
public sealed record SendBibleMessageRequest(string Body, IReadOnlyList<string>? Passages = null, string? Translation = null);

internal sealed class SendChatMessageRequestValidator : AbstractValidator<SendChatMessageRequest>
{
    public SendChatMessageRequestValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(ChatMessage.BodyMaxLength);
}

internal sealed class SendBibleMessageRequestValidator : AbstractValidator<SendBibleMessageRequest>
{
    public const int MaxPassages = 5;

    public SendBibleMessageRequestValidator()
    {
        RuleFor(x => x.Body).NotEmpty().MaximumLength(ChatMessage.BodyMaxLength);
        RuleFor(x => x.Passages).Must(p => p!.Count <= MaxPassages).When(x => x.Passages is not null)
            .WithMessage(_ => L.T("K jedné zprávě jde připojit nejvýš 5 míst.", "You can attach at most 5 passages to one message."));
    }
}

public interface IChatRepository
{
    /// <summary>Nejnovější zprávy (nebo ty starší než <paramref name="before"/>), od nejnovější.</summary>
    /// <param name="chapter">Jen zprávy k téhle kapitole nebo k jejím veršům.</param>
    Task<IReadOnlyList<ChatMessageDto>> ListAsync(bool aboutBible, string? chapter, DateTimeOffset? before, int count, CancellationToken cancellationToken);

    /// <summary>Lidé s účtem v kostele, které jde označit.</summary>
    /// <param name="onlyAuthors">Jen ti, kdo už v chatu něco napsali.</param>
    Task<IReadOnlyList<PersonRefDto>> ListPeopleAsync(bool onlyAuthors, CancellationToken cancellationToken);

    Task<UnreadDto> CountUnreadAsync(bool aboutBible, Guid personId, CancellationToken cancellationToken);

    Task MarkSeenAsync(bool aboutBible, Guid personId, DateTimeOffset until, CancellationToken cancellationToken);

    Task<ChatMessage?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(ChatMessage message);

    void Remove(ChatMessage message);
}

public interface IChatService
{
    Task<ChatPageDto> ListAsync(DateTimeOffset? before, CancellationToken cancellationToken);

    Task<ChatPageDto> ListBibleAsync(string? chapter, DateTimeOffset? before, CancellationToken cancellationToken);

    Task<Guid> SendBibleAsync(SendBibleMessageRequest request, CancellationToken cancellationToken);

    Task<Guid> SendAsync(SendChatMessageRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<PersonRefDto>> ListPeopleAsync(CancellationToken cancellationToken);

    Task<ChatUnreadDto> GetUnreadAsync(CancellationToken cancellationToken);

    Task MarkSeenAsync(ChatSeenRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Společný chat kostela. Záměrně bez oprávnění: číst a psát smí každý, kdo je v kostele (i nečlen bez role).
/// Smazat zprávu smí jen její autor a správce.
/// </summary>
internal sealed class ChatService(
    IChatRepository chat,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IChatNotifier notifier,
    IValidator<SendChatMessageRequest> validator,
    IValidator<SendBibleMessageRequest> bibleValidator) : IChatService
{
    private const int PageSize = 100;

    public Task<ChatPageDto> ListAsync(DateTimeOffset? before, CancellationToken cancellationToken) => PageAsync(false, null, before, cancellationToken);

    public Task<ChatPageDto> ListBibleAsync(string? chapter, DateTimeOffset? before, CancellationToken cancellationToken)
    {
        if (chapter is not null && !ChapterRef.TryParse(chapter, out _))
        {
            throw new NotFoundException(L.T("Kapitola", "Chapter"), chapter);
        }

        return PageAsync(true, chapter, before, cancellationToken);
    }

    private async Task<ChatPageDto> PageAsync(bool aboutBible, string? chapter, DateTimeOffset? before, CancellationToken cancellationToken)
    {
        // O jednu navíc – podle ní se pozná, že existují starší zprávy.
        var newestFirst = await chat.ListAsync(aboutBible, chapter, before, PageSize + 1, cancellationToken);
        return new ChatPageDto([.. newestFirst.Take(PageSize).Reverse()], newestFirst.Count > PageSize);
    }

    public async Task<Guid> SendAsync(SendChatMessageRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var message = ChatMessage.Create(request.Body, currentUser.PersonId, clock.Now);
        await MentionAsync(message, cancellationToken);
        chat.Add(message);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        notifier.MessageSent(currentUser.OrganizationId, message.Id);
        return message.Id;
    }

    public async Task<Guid> SendBibleAsync(SendBibleMessageRequest request, CancellationToken cancellationToken)
    {
        await bibleValidator.ValidateAndThrowAsync(request, cancellationToken);
        var version = BibleVersions.Find(request.Translation);
        var passages = (request.Passages ?? []).Select(p =>
            BiblePassage.Parse(p) is { } passage && version is not null && passage.IsIn(version)
                ? passage.Code
                : throw new NotFoundException(L.T("Místo v Bibli", "Bible passage"), p)).Distinct().ToList();
        var message = ChatMessage.CreateAboutBible(request.Body, passages, version?.Id, currentUser.PersonId, clock.Now);
        await MentionAsync(message, cancellationToken);
        chat.Add(message);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        notifier.MessageSent(currentUser.OrganizationId, message.Id);
        return message.Id;
    }

    /// <summary>
    /// Koho jde označit. Kdo nesmí vidět lidi ani rozpis (nový člověk bez role), dostane jen ty, kdo už v chatu píšou –
    /// jinak by se přes zavináč dal vypsat celý kostel.
    /// </summary>
    public Task<IReadOnlyList<PersonRefDto>> ListPeopleAsync(CancellationToken cancellationToken) =>
        chat.ListPeopleAsync(
            !currentUser.HasPermission(Permissions.PeopleDirectory) && !currentUser.HasPermission(Permissions.ScheduleRead) && !currentUser.HasPermission(Permissions.TeamsRead),
            cancellationToken);

    public async Task<ChatUnreadDto> GetUnreadAsync(CancellationToken cancellationToken) => new(
        await chat.CountUnreadAsync(false, currentUser.PersonId, cancellationToken),
        await chat.CountUnreadAsync(true, currentUser.PersonId, cancellationToken));

    public Task MarkSeenAsync(ChatSeenRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var until = request.Until < clock.Now ? request.Until : clock.Now;
        return chat.MarkSeenAsync(request.AboutBible, currentUser.PersonId, until.ToUniversalTime(), cancellationToken);
    }

    private async Task MentionAsync(ChatMessage message, CancellationToken cancellationToken)
    {
        var mentioned = ChatMessage.MentionedIn(message.Body);
        if (mentioned.Count > 0)
        {
            var allowed = (await ListPeopleAsync(cancellationToken)).Select(p => p.Id).ToHashSet();
            message.Mention([.. mentioned.Where(allowed.Contains)]);
        }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var message = await chat.GetAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Zpráva", "Message"), id);
        if (message.AuthorPersonId != currentUser.PersonId && !currentUser.IsAdmin())
        {
            throw new ForbiddenAccessException();
        }

        chat.Remove(message);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
