using ChRM.Domain.Organizations;
using FluentValidation;

namespace ChRM.Application.Churches;

/// <summary>Kostel v seznamu „moje kostely“ (přepínač v hlavičce).</summary>
public sealed record MyChurchDto(Guid Id, string Name, string? City, IReadOnlyList<string> Roles, bool IsCurrent);

/// <summary>Co uvidí člověk, který otevře pozvánkový odkaz.</summary>
public sealed record InviteInfoDto(string ChurchName, string? City, bool IsMember, bool HasPendingRequest);

public sealed record CreateChurchRequest(string Name, string? City);

public sealed record JoinChurchRequest(string? Message);

public sealed record SwitchChurchRequest(Guid ChurchId);

/// <summary>Výsledek pozvánkového odkazu: buď je člověk rovnou uvnitř (už byl pozvaný e-mailem), nebo čeká na schválení.</summary>
public sealed record JoinResultDto(bool Joined, bool Pending);

public sealed record JoinRequestDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string? Message,
    DateTimeOffset CreatedAt,
    JoinRequestMatchDto? SuggestedPerson);

/// <summary>Návrh, se kterou osobou v seznamu žádost propojit (stejný e-mail nebo jméno).</summary>
public sealed record JoinRequestMatchDto(Guid PersonId, string FirstName, string LastName, bool ByEmail);

/// <param name="ExistingPersonId">Propojit s osobou, která už v seznamu je (např. z rozpisu). Jinak se založí nová.</param>
public sealed record ApproveJoinRequest(Guid? ExistingPersonId);

public sealed record ChurchSettingsDto(Guid Id, string Name, string? City, string InviteCode, int PendingRequests, DateTimeOffset CreatedAt);

public sealed record UpdateChurchRequest(string Name, string? City);

internal sealed class CreateChurchRequestValidator : AbstractValidator<CreateChurchRequest>
{
    public CreateChurchRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Organization.NameMaxLength);
        RuleFor(x => x.City).MaximumLength(Organization.CityMaxLength);
    }
}

internal sealed class UpdateChurchRequestValidator : AbstractValidator<UpdateChurchRequest>
{
    public UpdateChurchRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Organization.NameMaxLength);
        RuleFor(x => x.City).MaximumLength(Organization.CityMaxLength);
    }
}

internal sealed class JoinChurchRequestValidator : AbstractValidator<JoinChurchRequest>
{
    public JoinChurchRequestValidator() => RuleFor(x => x.Message).MaximumLength(JoinRequest.MessageMaxLength);
}
