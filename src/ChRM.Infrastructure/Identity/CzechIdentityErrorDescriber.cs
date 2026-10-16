using Microsoft.AspNetCore.Identity;

namespace ChRM.Infrastructure.Identity;

/// <summary>České hlášky Identity, které uvidí uživatel (hlavně politika hesel).</summary>
internal sealed class CzechIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"Heslo musí mít alespoň {length} znaků." };

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        new() { Code = nameof(PasswordRequiresUniqueChars), Description = $"Heslo musí obsahovat alespoň {uniqueChars} různých znaků." };

    public override IdentityError PasswordRequiresDigit() =>
        new() { Code = nameof(PasswordRequiresDigit), Description = "Heslo musí obsahovat číslici." };

    public override IdentityError PasswordRequiresLower() =>
        new() { Code = nameof(PasswordRequiresLower), Description = "Heslo musí obsahovat malé písmeno." };

    public override IdentityError PasswordRequiresUpper() =>
        new() { Code = nameof(PasswordRequiresUpper), Description = "Heslo musí obsahovat velké písmeno." };

    public override IdentityError InvalidToken() =>
        new() { Code = nameof(InvalidToken), Description = "Odkaz je neplatný nebo vypršel." };

    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = "Tento e-mail už používá jiný účet." };

    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = "Tento e-mail už používá jiný účet." };
}
