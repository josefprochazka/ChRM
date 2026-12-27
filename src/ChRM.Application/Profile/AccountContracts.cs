using FluentValidation;

namespace ChRM.Application.Profile;

/// <summary>Účet a jeho nastavení (jméno, jazyk, vlastní AI klíč). Implementace v Infrastructure (Identity).</summary>
public interface IAccountProfileService
{
    Task<MeDto> GetMeAsync(CancellationToken cancellationToken);

    Task UpdateProfileAsync(UpdateProfileRequest request, CancellationToken cancellationToken);

    Task SetLanguageAsync(SetLanguageRequest request, CancellationToken cancellationToken);

    /// <summary>Uloží vlastní API klíč (Claude / Gemini) šifrovaně. Celý klíč se už nikdy nevrací.</summary>
    Task<AiKeyDto> SetAiKeyAsync(SetAiKeyRequest request, CancellationToken cancellationToken);

    Task RemoveAiKeyAsync(CancellationToken cancellationToken);

    /// <summary>Nabídne vlastní klíč ostatním. Jen Gemini – placený klíč by někdo jiný utrácel.</summary>
    Task ShareAiKeyAsync(bool shared, CancellationToken cancellationToken);

    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken);
}

public static class Languages
{
    public const string Czech = "cs";
    public const string English = "en";

    public static IReadOnlyList<string> All { get; } = [Czech, English];

    public static string Normalize(string? language) =>
        All.FirstOrDefault(l => string.Equals(l, language, StringComparison.OrdinalIgnoreCase)) ?? Czech;
}

public sealed record UpdateProfileRequest(string FirstName, string? LastName);

public sealed record SetLanguageRequest(string Language);

public sealed record SetAiKeyRequest(string Key);

public sealed record ShareAiKeyRequest(bool Shared);

public sealed record ChangePasswordRequest(string? CurrentPassword, string NewPassword);

internal sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(Domain.People.Person.NameMaxLength);
        RuleFor(x => x.LastName).MaximumLength(Domain.People.Person.NameMaxLength);
    }
}

internal sealed class SetLanguageRequestValidator : AbstractValidator<SetLanguageRequest>
{
    public SetLanguageRequestValidator() => RuleFor(x => x.Language).Must(l => Languages.All.Contains(l));
}

internal sealed class SetAiKeyRequestValidator : AbstractValidator<SetAiKeyRequest>
{
    public SetAiKeyRequestValidator() => RuleFor(x => x.Key).NotEmpty().MinimumLength(20).MaximumLength(300)
        .Matches(@"^[A-Za-z0-9_\-\.]+$").WithMessage(_ => L.T("Klíč obsahuje nepovolené znaky.", "The key contains invalid characters."));
}

internal sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).MaximumLength(256);
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(256);
    }
}
