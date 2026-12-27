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
    DateTimeOffset? UpdatedAt,
    int Revision);

/// <summary>Řádek v seznamu, bez textu zápisu.</summary>
public sealed record ElderNoteListItemDto(Guid Id, DateOnly MeetingOn, string Title, PersonRefDto Author, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt);

/// <summary>Při úpravě musí <paramref name="Revision"/> sedět s uloženou, jinak by se přepsala cizí změna.</summary>
public sealed record UpsertElderNoteRequest(DateOnly MeetingOn, string Title, string Body, int Revision = 0);

public sealed record ElderNoteSavedDto(int Revision);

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

    Task<IReadOnlyList<ElderNoteListItemDto>> ListAsync(CancellationToken cancellationToken);

    Task<ElderNoteDto?> FindAsync(Guid id, CancellationToken cancellationToken);
}

public interface IElderNoteService
{
    Task<IReadOnlyList<ElderNoteListItemDto>> ListAsync(CancellationToken cancellationToken);

    Task<ElderNoteDto> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Guid> CreateAsync(UpsertElderNoteRequest request, CancellationToken cancellationToken);

    Task<ElderNoteSavedDto> UpdateAsync(Guid id, UpsertElderNoteRequest request, CancellationToken cancellationToken);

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
    public Task<IReadOnlyList<ElderNoteListItemDto>> ListAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.EldersNotes);
        return notes.ListAsync(cancellationToken);
    }

    public async Task<ElderNoteDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.EldersNotes);
        return await notes.FindAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Zápis", "Note"), id);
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

    public async Task<ElderNoteSavedDto> UpdateAsync(Guid id, UpsertElderNoteRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.EldersNotes);
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var note = await LoadAsync(id, cancellationToken);
        if (note.Revision != request.Revision)
        {
            throw new ConflictException(L.T("Zápis mezitím upravil někdo jiný.", "Someone else has edited the note in the meantime."));
        }

        note.Edit(request.MeetingOn, request.Title, request.Body, clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ElderNoteSavedDto(note.Revision);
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
