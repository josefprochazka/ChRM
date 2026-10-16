using ChRM.Application.People;
using ChRM.Domain.Notes;
using FluentValidation;

namespace ChRM.Application.Notes;

public sealed record NoteDto(
    Guid Id,
    Guid PersonId,
    string Text,
    PersonRefDto Author,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    bool CanEdit = false);

public sealed record CareAssignmentDto(Guid Id, Guid PersonId, PersonRefDto Caregiver, DateOnly AssignedOn, DateOnly? EndedOn);

public sealed record NoteTextRequest(string Text);

public sealed record AssignCaregiverRequest(Guid CaregiverPersonId, DateOnly? AssignedOn);

internal sealed class NoteTextRequestValidator : AbstractValidator<NoteTextRequest>
{
    public NoteTextRequestValidator() => RuleFor(x => x.Text).NotEmpty().MaximumLength(PersonNote.TextMaxLength);
}

internal sealed class AssignCaregiverRequestValidator : AbstractValidator<AssignCaregiverRequest>
{
    public AssignCaregiverRequestValidator() => RuleFor(x => x.CaregiverPersonId).NotEmpty();
}
