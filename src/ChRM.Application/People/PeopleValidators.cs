using ChRM.Domain.People;
using FluentValidation;

namespace ChRM.Application.People;

// Ukázka: validace vstupů FluentValidation – chyby se vrací jako 400 ValidationProblemDetails.
internal sealed class CreatePersonRequestValidator : AbstractValidator<CreatePersonRequest>
{
    public CreatePersonRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(Person.NameMaxLength);
        RuleFor(x => x.LastName).MaximumLength(Person.NameMaxLength);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(Person.EmailMaxLength).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(Person.PhoneMaxLength);
        RuleFor(x => x.MembershipStatus).IsInEnum();
    }
}

internal sealed class UpdatePersonRequestValidator : AbstractValidator<UpdatePersonRequest>
{
    public UpdatePersonRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(Person.NameMaxLength);
        RuleFor(x => x.LastName).MaximumLength(Person.NameMaxLength);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(Person.EmailMaxLength).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(Person.PhoneMaxLength);
        RuleFor(x => x.MembershipStatus).IsInEnum();
        RuleFor(x => x.Nickname).MaximumLength(Person.NicknameMaxLength);
        RuleFor(x => x.Version).NotEmpty();
    }
}

internal sealed class PersonFilterValidator : AbstractValidator<PersonFilter>
{
    public PersonFilterValidator()
    {
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Membership).IsInEnum().When(x => x.Membership is not null);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

internal sealed class AssignServiceRequestValidator : AbstractValidator<AssignServiceRequest>
{
    public AssignServiceRequestValidator() => RuleFor(x => x.ServiceTypeId).NotEmpty();
}
