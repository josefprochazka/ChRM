using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.People;
using ChRM.Domain.Common;
using ChRM.Domain.Notes;
using FluentValidation;

namespace ChRM.Application.Notes;

public interface INoteService
{
    Task<IReadOnlyList<NoteDto>> ListAsync(Guid personId, CancellationToken cancellationToken);

    Task<NoteDto> CreateAsync(Guid personId, NoteTextRequest request, CancellationToken cancellationToken);

    Task<NoteDto> UpdateAsync(Guid personId, Guid noteId, NoteTextRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid personId, Guid noteId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CareAssignmentDto>> ListCaregiversAsync(Guid personId, CancellationToken cancellationToken);

    Task<CareAssignmentDto> AssignCaregiverAsync(Guid personId, AssignCaregiverRequest request, CancellationToken cancellationToken);

    Task EndCareAsync(Guid personId, Guid assignmentId, CancellationToken cancellationToken);

    /// <summary>Lidé, kterým se přihlášený uživatel věnuje.</summary>
    Task<IReadOnlyList<PersonRefDto>> ListMyPeopleAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Poznámky a „kdo se komu věnuje“. Poznámky vidí vedoucí a admin u všech,
/// ostatní jen u lidí, kterým se věnují.
/// </summary>
internal sealed class NoteService(
    INoteRepository notes,
    ICareAssignmentRepository care,
    IPersonRepository people,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<NoteTextRequest> textValidator,
    IValidator<AssignCaregiverRequest> assignValidator) : INoteService
{
    public async Task<IReadOnlyList<NoteDto>> ListAsync(Guid personId, CancellationToken cancellationToken)
    {
        await EnsureCanAccessPersonAsync(personId, cancellationToken);
        var list = await notes.ListAsync(personId, cancellationToken);
        return [.. list.Select(n => n with { CanEdit = CanEdit(n.Author.Id) })];
    }

    public async Task<NoteDto> CreateAsync(Guid personId, NoteTextRequest request, CancellationToken cancellationToken)
    {
        await textValidator.ValidateAndThrowAsync(request, cancellationToken);
        await EnsureCanAccessPersonAsync(personId, cancellationToken);

        var note = PersonNote.Create(personId, currentUser.PersonId, request.Text, clock.Now);
        notes.Add(note);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await FindAsync(personId, note.Id, cancellationToken);
    }

    public async Task<NoteDto> UpdateAsync(Guid personId, Guid noteId, NoteTextRequest request, CancellationToken cancellationToken)
    {
        await textValidator.ValidateAndThrowAsync(request, cancellationToken);
        var note = await LoadEditableAsync(personId, noteId, cancellationToken);

        note.Edit(request.Text, clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await FindAsync(personId, noteId, cancellationToken);
    }

    public async Task DeleteAsync(Guid personId, Guid noteId, CancellationToken cancellationToken)
    {
        var note = await LoadEditableAsync(personId, noteId, cancellationToken);
        notes.Remove(note);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CareAssignmentDto>> ListCaregiversAsync(Guid personId, CancellationToken cancellationToken)
    {
        await EnsureCanAccessPersonAsync(personId, cancellationToken);
        return await care.ListForPersonAsync(personId, cancellationToken);
    }

    public async Task<CareAssignmentDto> AssignCaregiverAsync(Guid personId, AssignCaregiverRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.CareManage);
        await assignValidator.ValidateAndThrowAsync(request, cancellationToken);

        if (!await people.ExistsAsync(personId, cancellationToken))
        {
            throw new NotFoundException("Člověk", personId);
        }

        var caregiver = await people.GetAsync(request.CaregiverPersonId, cancellationToken)
            ?? throw new NotFoundException("Člověk", request.CaregiverPersonId);
        if (!caregiver.HasAccess)
        {
            throw new DomainException("Věnovat se může jen člověk s přístupem do aplikace.");
        }

        if (await care.IsActiveCaregiverAsync(caregiver.Id, personId, cancellationToken))
        {
            throw new ConflictException("Tento člověk se mu už věnuje.");
        }

        var assignment = CareAssignment.Create(personId, caregiver.Id, request.AssignedOn ?? clock.Today);
        care.Add(assignment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return (await care.ListForPersonAsync(personId, cancellationToken)).First(a => a.Id == assignment.Id);
    }

    public async Task EndCareAsync(Guid personId, Guid assignmentId, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.CareManage);
        var assignment = await care.GetAsync(assignmentId, cancellationToken);
        if (assignment is null || assignment.PersonId != personId)
        {
            throw new NotFoundException("Přiřazení", assignmentId);
        }

        assignment.End(clock.Today);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public Task<IReadOnlyList<PersonRefDto>> ListMyPeopleAsync(CancellationToken cancellationToken) =>
        care.ListCaredPeopleAsync(currentUser.PersonId, cancellationToken);

    private bool CanEdit(Guid authorPersonId) => authorPersonId == currentUser.PersonId || currentUser.IsAdmin();

    private async Task EnsureCanAccessPersonAsync(Guid personId, CancellationToken cancellationToken)
    {
        if (currentUser.HasPermission(Permissions.NotesReadAll))
        {
            if (!await people.ExistsAsync(personId, cancellationToken))
            {
                throw new NotFoundException("Člověk", personId);
            }

            return;
        }

        if (!await care.IsActiveCaregiverAsync(currentUser.PersonId, personId, cancellationToken))
        {
            throw new ForbiddenAccessException("Poznámky vidíte jen u lidí, kterým se věnujete.");
        }
    }

    private async Task<PersonNote> LoadEditableAsync(Guid personId, Guid noteId, CancellationToken cancellationToken)
    {
        await EnsureCanAccessPersonAsync(personId, cancellationToken);
        var note = await notes.GetAsync(noteId, cancellationToken);
        if (note is null || note.PersonId != personId)
        {
            throw new NotFoundException("Poznámka", noteId);
        }

        return CanEdit(note.AuthorPersonId)
            ? note
            : throw new ForbiddenAccessException("Upravit poznámku může jen její autor nebo admin.");
    }

    private async Task<NoteDto> FindAsync(Guid personId, Guid noteId, CancellationToken cancellationToken)
    {
        var list = await notes.ListAsync(personId, cancellationToken);
        var note = list.FirstOrDefault(n => n.Id == noteId) ?? throw new NotFoundException("Poznámka", noteId);
        return note with { CanEdit = CanEdit(note.Author.Id) };
    }
}
