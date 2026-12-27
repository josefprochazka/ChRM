using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Application.People;
using ChRM.Domain.Forum;
using FluentValidation;

namespace ChRM.Application.Forum;

public sealed record ForumTopicListItemDto(
    Guid Id, string Title, PersonRefDto Author, DateTimeOffset CreatedAt, DateTimeOffset LastActivityAt, int ReplyCount);

public sealed record ForumReplyDto(Guid Id, string Body, PersonRefDto Author, DateTimeOffset CreatedAt);

public sealed record ForumTopicDto(
    Guid Id, string Title, string Body, PersonRefDto Author, DateTimeOffset CreatedAt, IReadOnlyList<ForumReplyDto> Replies);

public sealed record CreateForumTopicRequest(string Title, string Body);

public sealed record CreateForumReplyRequest(string Body);

internal sealed class CreateForumTopicRequestValidator : AbstractValidator<CreateForumTopicRequest>
{
    public CreateForumTopicRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ForumTopic.TitleMaxLength);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(ForumTopic.BodyMaxLength);
    }
}

internal sealed class CreateForumReplyRequestValidator : AbstractValidator<CreateForumReplyRequest>
{
    public CreateForumReplyRequestValidator() =>
        RuleFor(x => x.Body).NotEmpty().MaximumLength(ForumTopic.BodyMaxLength);
}

public interface IForumRepository
{
    Task<IReadOnlyList<ForumTopicListItemDto>> ListAsync(CancellationToken cancellationToken);

    Task<ForumTopicDto?> GetDetailAsync(Guid id, CancellationToken cancellationToken);

    Task<ForumTopic?> GetTopicAsync(Guid id, CancellationToken cancellationToken);

    Task<ForumReply?> GetReplyAsync(Guid topicId, Guid id, CancellationToken cancellationToken);

    void Add(ForumTopic topic);

    void Add(ForumReply reply);

    void Remove(ForumTopic topic);

    void Remove(ForumReply reply);
}

public interface IForumService
{
    Task<IReadOnlyList<ForumTopicListItemDto>> ListAsync(CancellationToken cancellationToken);

    Task<ForumTopicDto> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Guid> CreateTopicAsync(CreateForumTopicRequest request, CancellationToken cancellationToken);

    Task<Guid> ReplyAsync(Guid topicId, CreateForumReplyRequest request, CancellationToken cancellationToken);

    Task DeleteTopicAsync(Guid id, CancellationToken cancellationToken);

    Task DeleteReplyAsync(Guid topicId, Guid id, CancellationToken cancellationToken);
}

/// <summary>
/// Fórum kostela. Záměrně bez oprávnění: číst a psát smí každý, kdo je v kostele (i nečlen bez role).
/// Smazat příspěvek smí jen jeho autor a správce.
/// </summary>
internal sealed class ForumService(
    IForumRepository forum,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<CreateForumTopicRequest> topicValidator,
    IValidator<CreateForumReplyRequest> replyValidator) : IForumService
{
    public Task<IReadOnlyList<ForumTopicListItemDto>> ListAsync(CancellationToken cancellationToken) => forum.ListAsync(cancellationToken);

    public async Task<ForumTopicDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await forum.GetDetailAsync(id, cancellationToken) ?? throw TopicNotFound(id);

    public async Task<Guid> CreateTopicAsync(CreateForumTopicRequest request, CancellationToken cancellationToken)
    {
        await topicValidator.ValidateAndThrowAsync(request, cancellationToken);
        var topic = ForumTopic.Create(request.Title, request.Body, currentUser.PersonId, clock.Now);
        forum.Add(topic);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return topic.Id;
    }

    public async Task<Guid> ReplyAsync(Guid topicId, CreateForumReplyRequest request, CancellationToken cancellationToken)
    {
        await replyValidator.ValidateAndThrowAsync(request, cancellationToken);
        var topic = await LoadTopicAsync(topicId, cancellationToken);
        var reply = topic.Reply(request.Body, currentUser.PersonId, clock.Now);
        forum.Add(reply);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return reply.Id;
    }

    public async Task DeleteTopicAsync(Guid id, CancellationToken cancellationToken)
    {
        var topic = await LoadTopicAsync(id, cancellationToken);
        EnsureCanDelete(topic.AuthorPersonId);
        forum.Remove(topic);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteReplyAsync(Guid topicId, Guid id, CancellationToken cancellationToken)
    {
        var reply = await forum.GetReplyAsync(topicId, id, cancellationToken) ?? throw new NotFoundException(L.T("Odpověď", "Reply"), id);
        EnsureCanDelete(reply.AuthorPersonId);
        forum.Remove(reply);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private void EnsureCanDelete(Guid authorPersonId)
    {
        if (authorPersonId != currentUser.PersonId && !currentUser.IsAdmin())
        {
            throw new ForbiddenAccessException();
        }
    }

    private async Task<ForumTopic> LoadTopicAsync(Guid id, CancellationToken cancellationToken) =>
        await forum.GetTopicAsync(id, cancellationToken) ?? throw TopicNotFound(id);

    private static NotFoundException TopicNotFound(Guid id) => new(L.T("Téma", "Topic"), id);
}
