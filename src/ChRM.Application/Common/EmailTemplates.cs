using System.Net;
using ChRM.Application.Abstractions;

namespace ChRM.Application.Common;

/// <summary>Texty e-mailů. Odkazy obsahují jednorázový token, proto se e-maily nikdy nelogují.</summary>
public static class EmailTemplates
{
    public static EmailMessage Invitation(string to, string firstName, string link) =>
        Build(
            to,
            "Pozvánka do ChRM",
            firstName,
            "byl(a) jste pozván(a) do interního systému našeho společenství. Přihlásit se můžete účtem Google, nebo si nastavte heslo:",
            "Nastavit heslo",
            link,
            "Odkaz platí 3 dny.");

    public static EmailMessage PasswordReset(string to, string firstName, string link) =>
        Build(
            to,
            "Obnovení hesla do ChRM",
            firstName,
            "někdo (nejspíš vy) požádal o obnovení hesla. Nové heslo nastavíte zde:",
            "Nastavit nové heslo",
            link,
            "Odkaz platí 2 hodiny. Pokud jste o obnovení nežádal(a), e-mail ignorujte.");

    private static EmailMessage Build(string to, string subject, string firstName, string intro, string action, string link, string footer)
    {
        var name = WebUtility.HtmlEncode(firstName);
        var safeLink = WebUtility.HtmlEncode(link);
        var html = $"""
            <p>Dobrý den, {name},</p>
            <p>{intro}</p>
            <p><a href="{safeLink}">{action}</a></p>
            <p style="color:#666">{footer}</p>
            """;
        var text = $"Dobrý den, {firstName},\n\n{intro}\n{link}\n\n{footer}";
        return new EmailMessage(to, subject, html, text);
    }
}
