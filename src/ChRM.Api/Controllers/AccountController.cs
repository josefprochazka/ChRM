using ChRM.Application.Churches;
using ChRM.Application.Platform;
using ChRM.Application.Profile;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChRM.Api.Controllers;

/// <summary>Můj účet (platí pro celou platformu) – i bez kostela.</summary>
[ApiController]
[Route("api/account")]
[Produces("application/json")]
[Authorize(Policy = DependencyInjection.SignedInPolicy)]
public sealed class AccountController(IAccountProfileService account) : ControllerBase
{
    /// <summary>Kdo jsem, moje kostely a co smím v otevřeném kostele (React podle toho řídí UI).</summary>
    [HttpGet]
    public Task<MeDto> Get(CancellationToken cancellationToken) => account.GetMeAsync(cancellationToken);

    [HttpPut("profile")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest request, IValidator<UpdateProfileRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await account.UpdateProfileAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPut("language")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetLanguage(SetLanguageRequest request, IValidator<SetLanguageRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await account.SetLanguageAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPut("password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, IValidator<ChangePasswordRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await account.ChangePasswordAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Vlastní API klíč (Claude / Gemini). Uloží se šifrovaně, zpět se vrací jen konec pro poznání.</summary>
    [HttpPut("ai-key")]
    public async Task<AiKeyDto> SetAiKey(SetAiKeyRequest request, IValidator<SetAiKeyRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        return await account.SetAiKeyAsync(request, cancellationToken);
    }

    /// <summary>Správce platformy nabídne svůj bezplatný klíč Gemini všem, kdo vlastní nemají (nebo to zruší).</summary>
    [HttpPut("ai-key/shared")]
    [Authorize(Policy = DependencyInjection.PlatformAdminPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ShareAiKey(ShareAiKeyRequest request, CancellationToken cancellationToken)
    {
        await account.ShareAiKeyAsync(request.Shared, cancellationToken);
        return NoContent();
    }

    [HttpDelete("ai-key")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveAiKey(CancellationToken cancellationToken)
    {
        await account.RemoveAiKeyAsync(cancellationToken);
        return NoContent();
    }
}

/// <summary>Moje kostely: založení, přepnutí, vstup přes pozvánkový odkaz.</summary>
[ApiController]
[Route("api/churches")]
[Produces("application/json")]
[Authorize(Policy = DependencyInjection.SignedInPolicy)]
public sealed class ChurchesController(IChurchDirectory churches) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<MyChurchDto>> Mine(CancellationToken cancellationToken) => churches.ListMineAsync(cancellationToken);

    [HttpPost]
    [ProducesResponseType<MyChurchDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<MyChurchDto>> Create(CreateChurchRequest request, IValidator<CreateChurchRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var created = await churches.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("switch")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Switch(SwitchChurchRequest request, CancellationToken cancellationToken)
    {
        await churches.SwitchAsync(request.ChurchId, cancellationToken);
        return NoContent();
    }

    /// <summary>Náhled pozvánky – název kostela uvidí i nepřihlášený (aby věděl, kam se registruje).</summary>
    [HttpGet("invite/{code}")]
    [AllowAnonymous]
    public Task<InviteInfoDto> Invite(string code, CancellationToken cancellationToken) => churches.GetInviteInfoAsync(code, cancellationToken);

    /// <summary>„Nejste to vy?“ – při žádosti o vstup nabídne lidi ze seznamu (např. z rozpisu) se stejným jménem.</summary>
    [HttpGet("invite/{code}/suggestions")]
    public Task<IReadOnlyList<PersonSuggestionDto>> Suggestions(string code, [FromQuery] string? name, CancellationToken cancellationToken) =>
        churches.SuggestPeopleAsync(code, name ?? string.Empty, cancellationToken);

    [HttpPost("invite/{code}/join")]
    public async Task<JoinResultDto> Join(string code, JoinChurchRequest request, IValidator<JoinChurchRequest> validator, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        return await churches.JoinAsync(code, request, cancellationToken);
    }
}

/// <summary>Správa platformy – kostely jen jako čísla, blokace, smazání.</summary>
[ApiController]
[Route("api/platform")]
[Produces("application/json")]
[Authorize(Policy = DependencyInjection.PlatformAdminPolicy)]
public sealed class PlatformController(IPlatformAdminService platform) : ControllerBase
{
    [HttpGet("churches")]
    public Task<PlatformOverviewDto> Overview(CancellationToken cancellationToken) => platform.GetOverviewAsync(cancellationToken);

    [HttpPost("churches/{id:guid}/block")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Block(Guid id, CancellationToken cancellationToken)
    {
        await platform.SetBlockedAsync(id, true, cancellationToken);
        return NoContent();
    }

    [HttpPost("churches/{id:guid}/unblock")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Unblock(Guid id, CancellationToken cancellationToken)
    {
        await platform.SetBlockedAsync(id, false, cancellationToken);
        return NoContent();
    }

    [HttpDelete("churches/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await platform.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
