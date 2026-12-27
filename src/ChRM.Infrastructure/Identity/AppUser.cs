using Microsoft.AspNetCore.Identity;

namespace ChRM.Infrastructure.Identity;

/// <summary>
/// Přihlašovací účet (ASP.NET Core Identity) – jeden pro celou platformu, jako účet na Facebooku.
/// S kostely ho propojují osoby (Person.UserId); role a oprávnění platí vždy jen v kostele.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    /// <summary>Jazyk rozhraní a e-mailů („cs“ / „en“).</summary>
    public string Language { get; set; } = "cs";

    /// <summary>Naposledy otevřený kostel – po přihlášení se otevře znovu.</summary>
    public Guid? CurrentOrganizationId { get; set; }

    /// <summary>Vlastní API klíč (Claude / Gemini) zašifrovaný přes Data Protection. Nikdy se nevrací celý.</summary>
    public string? AiKeyProtected { get; set; }

    public string? AiKeyProvider { get; set; }

    /// <summary>Konec klíče pro poznání („…a1b2“).</summary>
    public string? AiKeyHint { get; set; }

    /// <summary>Správce platformy svůj (bezplatný) klíč nabídl všem, kdo vlastní nemají.</summary>
    public bool AiKeyShared { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

public static class ChrmClaimTypes
{
    public const string PersonId = "person_id";
    public const string OrganizationId = "org_id";
    public const string ChurchRole = "church_role";
    public const string ChurchPermission = "church_permission";
    public const string EmailVerified = "email_verified";

    /// <summary>Dívá se správce, ne člověk sám (jen čtení).</summary>
    public const string ViewAs = "view_as";
}
