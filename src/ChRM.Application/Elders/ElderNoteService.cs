using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.People;
using ChRM.Domain.Elders;
using FluentValidation;

namespace ChRM.Application.Elders;

public sealed record ElderNoteDto(
    Guid Id,
    DateOnly MeetingOn,
    string Title,
    string Body,
    PersonRefDto Author,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public sealed record UpsertElderNoteRequest(DateOnly MeetingOn, string Title, string Body);

internal sealed class UpsertElderNoteRequestValidator : AbstractValidator<UpsertElderNoteRequest>
{
    public UpsertElderNoteRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ElderNote.TitleMaxLength);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(ElderNote.BodyMaxLength);
    }
}

public interface IElderNoteRepository
{
    Task<ElderNote?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(ElderNote note);

    void Remove(ElderNote note);

    Task<IReadOnlyList<ElderNoteDto>> ListAsync(CancellationToken cancellationToken);
}

public interface IElderNoteService
{
    Task<IReadOnlyList<ElderNoteDto>> ListAsync(CancellationToken cancellationToken);

    Task<Guid> CreateAsync(UpsertElderNoteRequest request, CancellationToken cancellationToken);

    Task UpdateAsync(Guid id, UpsertElderNoteRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>Zápisky ze staršovstva. Každý starší může zápis přidat i opravit (je to společný zápis schůze).</summary>
internal sealed class ElderNoteService(
    IElderNoteRepository notes,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<UpsertElderNoteRequest> validator) : IElderNoteService
{
    public Task<IReadOnlyList<ElderNoteDto>> ListAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.EldersNotes);
        return notes.ListAsync(cancellationToken);
    }

    public async Task<Guid> CreateAsync(UpsertElderNoteRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.EldersNotes);
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var note = ElderNote.Create(request.MeetingOn, request.Title, request.Body, currentUser.PersonId, clock.Now);
        notes.Add(note);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return note.Id;
    }

    public async Task UpdateAsync(Guid id, UpsertElderNoteRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.EldersNotes);
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var note = await LoadAsync(id, cancellationToken);
        note.Edit(request.MeetingOn, request.Title, request.Body, clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.EldersNotes);
        notes.Remove(await LoadAsync(id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<ElderNote> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await notes.GetAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Zápis", "Note"), id);
}
