using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Application.People;
using ChRM.Domain.Chat;
using FluentValidation;

namespace ChRM.Application.Chat;

public sealed record ChatMessageDto(Guid Id, string Body, PersonRefDto Author, DateTimeOffset CreatedAt);

/// <summary>Část chatu, od nejstarší zprávy po nejnovější. <paramref name="HasOlder"/> = před ní jsou ještě další.</summary>
public sealed record ChatPageDto(IReadOnlyList<ChatMessageDto> Messages, bool HasOlder);

public sealed record SendChatMessageRequest(string Body);

internal sealed class SendChatMessageRequestValidator : AbstractValidator<SendChatMessageRequest>
{
    public SendChatMessageRequestValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(ChatMessage.BodyMaxLength);
}

public interface IChatRepository
{
    /// <summary>Nejnovější zprávy (nebo ty starší než <paramref name="before"/>), od nejnovější.</summary>
    Task<IReadOnlyList<ChatMessageDto>> ListAsync(DateTimeOffset? before, int count, CancellationToken cancellationToken);

    Task<ChatMessage?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(ChatMessage message);

    void Remove(ChatMessage message);
}

public interface IChatService
{
    Task<ChatPageDto> ListAsync(DateTimeOffset? before, CancellationToken cancellationToken);

    Task<Guid> SendAsync(SendChatMessageRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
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
    IValidator<SendChatMessageRequest> validator) : IChatService
{
    private const int PageSize = 100;

    public async Task<ChatPageDto> ListAsync(DateTimeOffset? before, CancellationToken cancellationToken)
    {
        // O jednu navíc – podle ní se pozná, že existují starší zprávy.
        var newestFirst = await chat.ListAsync(before, PageSize + 1, cancellationToken);
        return new ChatPageDto([.. newestFirst.Take(PageSize).Reverse()], newestFirst.Count > PageSize);
    }

    public async Task<Guid> SendAsync(SendChatMessageRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var message = ChatMessage.Create(request.Body, currentUser.PersonId, clock.Now);
        chat.Add(message);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return message.Id;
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
