using ChRM.Application.Common;
using ChRM.Infrastructure.Identity;
using FluentValidation;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace ChRM.Api.Controllers;

public sealed record LoginRequest(string Email, string Password);

public sealed record RegisterRequest(string FirstName, string? LastName, string Email, string Password, string? Language);

public sealed record EmailRequest(string Email);

public sealed record ConfirmEmailRequest(Guid UserId, string Token);

public sealed record SetPasswordRequest(Guid UserId, string Token, string Password);

public sealed record AntiforgeryTokenResponse(string Token);

/// <param name="ChurchCreationOpen">false = nový kostel založí jen správce platformy.</param>
public sealed record AuthOptionsResponse(bool GoogleEnabled, bool ChurchCreationOpen);

internal sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
    }
}

internal sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Language).MaximumLength(5);
    }
}

internal sealed class EmailRequestValidator : AbstractValidator<EmailRequest>
{
    public EmailRequestValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
}

internal sealed class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2000);
    }
}

internal sealed class SetPasswordRequestValidator : AbstractValidator<SetPasswordRequest>
{
    public SetPasswordRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
    }
}

/// <summary>
/// Registrace a přihlášení. Účet si založí kdokoli (jako na Facebooku); do kostela se dostane až pozvánkou
/// nebo schválenou žádostí. Odpovědi jsou obecné, aby nešlo zjistit, kdo v systému je.
/// </summary>
[ApiController]
[Route("api/auth")]
[AllowAnonymous]
[EnableRateLimiting(DependencyInjection.AuthRateLimitPolicy)]
public sealed class AuthController(
    ISignInService signIn,
    IAntiforgery antiforgery,
    IAuthenticationSchemeProvider schemes,
    IOptions<AppOptions> appOptions) : ControllerBase
{
    private const string GoogleScheme = "Google";

    /// <summary>Antiforgery token pro SPA (cookie + hlavička X-XSRF-TOKEN). Volat po načtení a po přihlášení/odhlášení.</summary>
    [HttpGet("antiforgery")]
    [DisableRateLimiting]
    public ActionResult<AntiforgeryTokenResponse> Antiforgery()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return new AntiforgeryTokenResponse(tokens.RequestToken!);
    }

    /// <summary>Které způsoby přihlášení jsou zapnuté (Google jen s nastaveným ClientId) a kdo smí zakládat kostely.</summary>
    [HttpGet("options")]
    [DisableRateLimiting]
    public async Task<AuthOptionsResponse> AuthOptions() =>
        new(await schemes.GetSchemeAsync(GoogleScheme) is not null, !appOptions.Value.OnlyPlatformAdminCreatesChurches);

    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(RegisterRequest request, IValidator<RegisterRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var result = await signIn.RegisterAsync(
            new RegisterCommand(request.FirstName, request.LastName, request.Email, request.Password, request.Language),
            cancellationToken);
        return ToResult(result);
    }

    /// <summary>Odkaz z e-mailu: potvrdí e-mail a rovnou přihlásí.</summary>
    [HttpPost("confirm-email")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailRequest request, IValidator<ConfirmEmailRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var outcome = await signIn.ConfirmEmailAsync(request.UserId, request.Token, cancellationToken);
        return outcome == SignInOutcome.Success
            ? NoContent()
            : Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: L.T("Odkaz nefunguje", "The link does not work"),
                detail: L.T("Odkaz je neplatný nebo vypršel. Přihlas se a pošleme nový.", "The link is invalid or has expired. Sign in and we will send a new one."));
    }

    [HttpPost("resend-confirmation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResendConfirmation(EmailRequest request, IValidator<EmailRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await signIn.ResendConfirmationAsync(request.Email, cancellationToken);
        return NoContent();
    }

    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, IValidator<LoginRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var outcome = await signIn.PasswordSignInAsync(request.Email, request.Password, cancellationToken);
        var title = L.T("Přihlášení se nezdařilo", "Sign-in failed");

        return outcome switch
        {
            SignInOutcome.Success => NoContent(),
            SignInOutcome.EmailNotConfirmed => Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: L.T("Potvrď e-mail", "Confirm your e-mail"),
                detail: L.T("Poslali jsme ti e-mail s odkazem. Klikni na něj a jsi uvnitř.", "We sent you an e-mail with a link. Click it and you are in."),
                type: "email-not-confirmed"),
            SignInOutcome.LockedOut => Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: title,
                detail: L.T(
                    "Účet je po opakovaných chybných pokusech dočasně zamčený. Zkus to za 15 minut.",
                    "The account is temporarily locked after repeated failed attempts. Try again in 15 minutes.")),
            _ => Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: title,
                detail: L.T("Nesprávný e-mail nebo heslo.", "Wrong e-mail or password.")),
        };
    }

    // Ukázka: externí přihlášení ASP.NET Core (Google OAuth) – Google ověří totožnost, aplikace rozhodne o přístupu.
    [HttpGet("google")]
    public IActionResult Google([FromQuery] string? returnUrl)
    {
        var target = Url.Action(nameof(GoogleComplete), new { returnUrl = SafeReturnUrl(returnUrl) })!;
        var properties = signIn.CreateExternalChallenge(GoogleScheme, target);
        return Challenge(properties, GoogleScheme);
    }

    [HttpGet("google/complete")]
    public async Task<IActionResult> GoogleComplete([FromQuery] string? returnUrl, CancellationToken cancellationToken)
    {
        var outcome = await signIn.ExternalSignInAsync(cancellationToken);
        return LocalRedirect(outcome == SignInOutcome.Success ? SafeReturnUrl(returnUrl) : "/login?error=google");
    }

    [HttpPost("logout")]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    /// <summary>Vždy 204 – nikdy neprozradí, jestli e-mail existuje.</summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ForgotPassword(EmailRequest request, IValidator<EmailRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await signIn.RequestPasswordResetAsync(request.Email, cancellationToken);
        return NoContent();
    }

    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(SetPasswordRequest request, IValidator<SetPasswordRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        return ToResult(await signIn.ResetPasswordAsync(request.UserId, request.Token, request.Password));
    }

    /// <summary>Jen cesta v rámci aplikace – ochrana proti přesměrování na cizí web.</summary>
    private static string SafeReturnUrl(string? returnUrl) =>
        returnUrl is { Length: > 1 } && returnUrl[0] == '/' && returnUrl[1] is not '/' and not '\\' ? returnUrl : "/";

    private IActionResult ToResult(IdentityResult result)
    {
        if (result.Succeeded)
        {
            return NoContent();
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(error.Code == "InvalidToken" ? "token" : "password", error.Description);
        }

        return ValidationProblem(ModelState);
    }
}
