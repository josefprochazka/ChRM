using Microsoft.AspNetCore.Identity;

namespace ChRM.Infrastructure.Identity;

/// <summary>Hlášky Identity, které uvidí uživatel (hlavně politika hesel) – česky nebo anglicky podle jazyka.</summary>
internal sealed class ChrmIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), $"Heslo musí mít alespoň {length} znaků.", $"The password must have at least {length} characters.");

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        Error(nameof(PasswordRequiresUniqueChars), $"Heslo musí obsahovat alespoň {uniqueChars} různých znaků.", $"The password must contain at least {uniqueChars} different characters.");

    public override IdentityError PasswordRequiresDigit() =>
        Error(nameof(PasswordRequiresDigit), "Heslo musí obsahovat číslici.", "The password must contain a digit.");

    public override IdentityError PasswordRequiresLower() =>
        Error(nameof(PasswordRequiresLower), "Heslo musí obsahovat malé písmeno.", "The password must contain a lowercase letter.");

    public override IdentityError PasswordRequiresUpper() =>
        Error(nameof(PasswordRequiresUpper), "Heslo musí obsahovat velké písmeno.", "The password must contain an uppercase letter.");

    public override IdentityError PasswordMismatch() =>
        Error(nameof(PasswordMismatch), "Současné heslo nesouhlasí.", "The current password is incorrect.");

    public override IdentityError InvalidToken() =>
        Error(nameof(InvalidToken), "Odkaz je neplatný nebo vypršel.", "The link is invalid or has expired.");

    public override IdentityError InvalidEmail(string? email) =>
        Error(nameof(InvalidEmail), "Neplatný e-mail.", "Invalid e-mail.");

    public override IdentityError DuplicateEmail(string email) =>
        Error(nameof(DuplicateEmail), "Tento e-mail už používá jiný účet.", "This e-mail is already used by another account.");

    public override IdentityError DuplicateUserName(string userName) =>
        Error(nameof(DuplicateUserName), "Tento e-mail už používá jiný účet.", "This e-mail is already used by another account.");

    private static IdentityError Error(string code, string cs, string en) => new() { Code = code, Description = L.T(cs, en) };
}
