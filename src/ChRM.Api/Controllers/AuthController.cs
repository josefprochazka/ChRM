using ChRM.Infrastructure.Identity;
using FluentValidation;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ChRM.Api.Controllers;

public sealed record LoginRequest(string Email, string Password);

public sealed record ForgotPasswordRequest(string Email);

public sealed record SetPasswordRequest(Guid UserId, string Token, string Password);

public sealed record AntiforgeryTokenResponse(string Token);

internal sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
    }
}

internal sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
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
/// Přihlášení. Registrace neexistuje – účet vzniká jen tím, že admin dá člověku přístup.
/// Odpovědi jsou obecné, aby nešlo zjistit, kdo v systému je.
/// </summary>
[ApiController]
[Route("api/auth")]
[AllowAnonymous]
[EnableRateLimiting(DependencyInjection.AuthRateLimitPolicy)]
public sealed class AuthController(ISignInService signIn, IAntiforgery antiforgery) : ControllerBase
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

    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, IValidator<LoginRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var outcome = await signIn.PasswordSignInAsync(request.Email, request.Password);

        return outcome switch
        {
            SignInOutcome.Success => NoContent(),
            SignInOutcome.LockedOut => Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Přihlášení se nezdařilo",
                detail: "Účet je po opakovaných chybných pokusech dočasně zamčený. Zkuste to za 15 minut."),
            _ => Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Přihlášení se nezdařilo",
                detail: "Nesprávný e-mail nebo heslo, případně nemáte do aplikace přístup."),
        };
    }

    // Ukázka: externí přihlášení ASP.NET Core (Google OAuth) – Google ověří totožnost, aplikace rozhodne o přístupu.
    [HttpGet("google")]
    public IActionResult Google()
    {
        var properties = signIn.CreateExternalChallenge(GoogleScheme, Url.Action(nameof(GoogleComplete))!);
        return Challenge(properties, GoogleScheme);
    }

    [HttpGet("google/complete")]
    public async Task<IActionResult> GoogleComplete()
    {
        var outcome = await signIn.ExternalSignInAsync();
        return LocalRedirect(outcome == SignInOutcome.Success ? "/" : "/login?error=access-denied");
    }

    [HttpPost("logout")]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    /// <summary>Nastavení hesla z pozvánky (zároveň potvrdí e-mail).</summary>
    [HttpPost("accept-invitation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AcceptInvitation(SetPasswordRequest request, IValidator<SetPasswordRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        return ToResult(await signIn.AcceptInvitationAsync(request.UserId, request.Token, request.Password));
    }

    /// <summary>Vždy 204 – nikdy neprozradí, jestli e-mail existuje.</summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, IValidator<ForgotPasswordRequest> validator, CancellationToken cancellationToken)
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
