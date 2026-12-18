using ChRM.Domain.Groups;
using FluentValidation;

namespace ChRM.Application.Groups;

internal sealed class UpsertGroupRequestValidator : AbstractValidator<UpsertGroupRequest>
{
    public UpsertGroupRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(SmallGroup.NameMaxLength);
        RuleFor(x => x.Description).MaximumLength(SmallGroup.DescriptionMaxLength);
        RuleFor(x => x.MeetingDay).IsInEnum().When(x => x.MeetingDay is not null);
        RuleFor(x => x.LeaderPersonId).NotEmpty();
    }
}

internal sealed class AddGroupMemberRequestValidator : AbstractValidator<AddGroupMemberRequest>
{
    public AddGroupMemberRequestValidator() => RuleFor(x => x.PersonId).NotEmpty();
}

internal sealed class SaveAttendanceRequestValidator : AbstractValidator<SaveAttendanceRequest>
{
    public SaveAttendanceRequestValidator()
    {
        RuleFor(x => x.Entries).NotNull().Must(e => e.Count <= 500);
        RuleForEach(x => x.Entries).ChildRules(entry => entry.RuleFor(e => e.PersonId).NotEmpty());
        RuleFor(x => x.Entries)
            .Must(entries => entries.Select(e => e.PersonId).Distinct().Count() == entries.Count)
            .When(x => x.Entries is not null)
            .WithMessage(_ => L.T("Každý člověk smí být v docházce jen jednou.", "Each person may appear in the attendance only once."));
    }
}
