using System.Net;
using ChRM.Application.Abstractions;

namespace ChRM.Application.Common;

/// <summary>
/// Texty e-mailů v jazyce příjemce (čeština / angličtina). Odkazy obsahují jednorázový token,
/// proto se e-maily nikdy nelogují.
/// </summary>
public static class EmailTemplates
{
    public static EmailMessage ConfirmEmail(string to, string firstName, string link, bool english) =>
        Build(
            to,
            english ? "Confirm your e-mail for ChRM" : "Potvrď e-mail pro ChRM",
            firstName,
            english,
            english
                ? "welcome to ChRM! Please confirm that this e-mail belongs to you:"
                : "vítej v ChRM! Potvrď prosím, že tento e-mail patří tobě:",
            english ? "Confirm e-mail" : "Potvrdit e-mail",
            link,
            english ? "The link is valid for 2 days." : "Odkaz platí 2 dny.");

    public static EmailMessage ChurchInvitation(string to, string firstName, string churchName, string link, string guideLink, bool english) =>
        Build(
            to,
            english ? $"Invitation to {churchName} in ChRM" : $"Pozvánka do {churchName} v ChRM",
            firstName,
            english,
            english
                ? $"you have been invited to {churchName}. Here you will find the duty rota, your duties and more. Sign in or create an account with this e-mail address:"
                : $"zve tě {churchName}. Najdeš tu rozpis služeb, svoje služby a další. Přihlas se nebo si založ účet s touto e-mailovou adresou:",
            english ? "Open ChRM" : "Otevřít ChRM",
            link,
            english
                ? "If you already have an account, just sign in – the church will appear automatically."
                : "Pokud už účet máš, stačí se přihlásit – kostel se ti objeví sám.",
            guideLink);

    public static EmailMessage JoinApproved(string to, string firstName, string churchName, string link, string guideLink, bool english) =>
        Build(
            to,
            english ? $"Welcome to {churchName}" : $"Vítej v {churchName}",
            firstName,
            english,
            english
                ? $"your request to join {churchName} has been approved."
                : $"tvoje žádost o vstup do {churchName} byla schválena.",
            english ? "Open ChRM" : "Otevřít ChRM",
            link,
            null,
            guideLink);

    public static EmailMessage JoinRequested(string to, string churchName, string requesterName, string link, bool english) =>
        Build(
            to,
            english ? $"New request to join {churchName}" : $"Nová žádost o vstup do {churchName}",
            null,
            english,
            english
                ? $"{requesterName} asks to join {churchName}. Approve or reject the request in ChRM:"
                : $"{requesterName} žádá o vstup do {churchName}. Žádost schválíš nebo zamítneš v ChRM:",
            english ? "Show requests" : "Zobrazit žádosti",
            link,
            null);

    public static EmailMessage RolesRequested(
        string to, string churchName, string requesterName, IReadOnlyList<string> roleNames, string link, bool english) =>
        Build(
            to,
            english ? $"{requesterName} asks for a role in {churchName}" : $"{requesterName} žádá o roli v {churchName}",
            null,
            english,
            english
                ? $"{requesterName} asks for: {string.Join(", ", roleNames)}. Approve or reject the request in ChRM:"
                : $"{requesterName} žádá o: {string.Join(", ", roleNames)}. Žádost schválíš nebo zamítneš v ChRM:",
            english ? "Show requests" : "Zobrazit žádosti",
            link,
            null);

    public static EmailMessage RolesApproved(
        string to, string firstName, string churchName, IReadOnlyList<string> roleNames, string link, bool english) =>
        Build(
            to,
            english ? $"Your request in {churchName} has been approved" : $"Tvoje žádost v {churchName} je schválená",
            firstName,
            english,
            english
                ? $"you now have: {string.Join(", ", roleNames)}. See what is new for you in ChRM:"
                : $"teď máš navíc: {string.Join(", ", roleNames)}. Podívej se, co ti v ChRM přibylo:",
            english ? "Open ChRM" : "Otevřít ChRM",
            link,
            null);

    public static EmailMessage RolesRejected(
        string to, string firstName, string churchName, IReadOnlyList<string> roleNames, string link, bool english) =>
        Build(
            to,
            english ? $"Your request in {churchName}" : $"Tvoje žádost v {churchName}",
            firstName,
            english,
            english
                ? $"your church admin did not approve: {string.Join(", ", roleNames)}. You can see your roles and services here:"
                : $"správce kostela neschválil: {string.Join(", ", roleNames)}. Svoje role a služby uvidíš tady:",
            english ? "My roles and services" : "Moje role a služby",
            link,
            english ? "If you think it is a mistake, talk to your church admin." : "Jestli je to omyl, domluv se se správcem kostela.");

    public static EmailMessage PasswordReset(string to, string firstName, string link, bool english) =>
        Build(
            to,
            english ? "Reset your ChRM password" : "Obnovení hesla do ChRM",
            firstName,
            english,
            english
                ? "someone (probably you) asked to reset the password. Set a new one here:"
                : "někdo (nejspíš ty) požádal o obnovení hesla. Nové heslo nastavíš tady:",
            english ? "Set a new password" : "Nastavit nové heslo",
            link,
            english
                ? "The link is valid for 2 hours. If you did not ask for a reset, ignore this e-mail."
                : "Odkaz platí 2 hodiny. Pokud jsi o obnovení nežádal(a), e-mail ignoruj.");

    public static EmailMessage AlreadyRegistered(string to, string firstName, string link, bool english) =>
        Build(
            to,
            english ? "You already have a ChRM account" : "Účet v ChRM už máš",
            firstName,
            english,
            english
                ? "someone tried to create a new account with this e-mail, but you already have one. Just sign in (or reset your password):"
                : "někdo se pokusil založit nový účet s tímto e-mailem, ale ty už účet máš. Stačí se přihlásit (případně obnovit heslo):",
            english ? "Sign in" : "Přihlásit se",
            link,
            english ? "If it was not you, you can ignore this e-mail." : "Pokud jsi to nebyl(a) ty, e-mail ignoruj.");

    private static EmailMessage Build(
        string to, string subject, string? firstName, bool english, string intro, string action, string link, string? footer, string? guideLink = null)
    {
        var greeting = firstName is null
            ? english ? "Hi," : "Ahoj,"
            : english ? $"Hi {firstName}," : $"Ahoj {firstName},";
        var safeLink = WebUtility.HtmlEncode(link);
        var html = $"""
            <div style="font-family:Segoe UI,Arial,sans-serif;max-width:520px;color:#1e293b">
              <p style="font-size:16px">{WebUtility.HtmlEncode(greeting)}</p>
              <p style="font-size:16px;line-height:1.5">{WebUtility.HtmlEncode(intro)}</p>
              <p style="margin:28px 0"><a href="{safeLink}" style="background:#4f46e5;color:#fff;padding:12px 22px;border-radius:10px;text-decoration:none;font-weight:600">{WebUtility.HtmlEncode(action)}</a></p>
              {(guideLink is null ? string.Empty : GuideHtml(guideLink, english))}
              {(footer is null ? string.Empty : $"<p style=\"color:#64748b;font-size:14px\">{WebUtility.HtmlEncode(footer)}</p>")}
              <p style="color:#94a3b8;font-size:12px;margin-top:32px">ChRM</p>
            </div>
            """;
        var guide = guideLink is null
            ? string.Empty
            : string.Concat(GuideSteps(english).Select((s, i) => $"{i + 1}. {s.Title} – {s.Text}\n")) + $"{(english ? "Short guide" : "Krátký návod")}: {guideLink}\n\n";
        var text = $"{greeting}\n\n{intro}\n{link}\n\n{guide}{footer}".TrimEnd();
        return new EmailMessage(to, subject, html, text);
    }

    private static (string Title, string Text, string Color, string Background)[] GuideSteps(bool english) =>
    [
        english
            ? ("Get the app on your phone", "On your phone open the guide below, it shows you how.", "#6d28d9", "#ede9fe")
            : ("Dej si appku do mobilu", "V mobilu otevři návod níž, ukáže ti jak.", "#6d28d9", "#ede9fe"),
        english
            ? ("Open “My church”", "The other tiles are different apps.", "#1d4ed8", "#dbeafe")
            : ("Otevři „Můj kostel“", "Ostatní dlaždice jsou jiné appky.", "#1d4ed8", "#dbeafe"),
        english
            ? ("Check your role", "Everyone starts as a non-member. Do you play or serve? Ask for a role right in the app.", "#b45309", "#fef3c7")
            : ("Podívej se na svoji roli", "Každý začíná jako Nečlen. Hraješ nebo sloužíš? Řekni si o roli přímo v appce.", "#b45309", "#fef3c7"),
        english
            ? ("Look around", "Your role decides what you see.", "#047857", "#d1fae5")
            : ("Rozhlédni se", "Podle role uvidíš písně, rozpis a další.", "#047857", "#d1fae5"),
    ];

    /// <summary>Barevné kroky a odkaz na celý návod (tabulka, ať to drží i v Outlooku).</summary>
    private static string GuideHtml(string guideLink, bool english)
    {
        var rows = string.Concat(GuideSteps(english).Select((s, i) => $"""
            <tr><td style="background:{s.Background};border-radius:12px;padding:12px 16px;font-size:15px;line-height:1.4">
              <b style="color:{s.Color}">{i + 1}. {WebUtility.HtmlEncode(s.Title)}</b><br>{WebUtility.HtmlEncode(s.Text)}
            </td></tr>
            """));
        return $"""
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="border-collapse:separate;border-spacing:0 8px">{rows}</table>
            <p style="font-size:15px"><a href="{WebUtility.HtmlEncode(guideLink)}" style="color:#1d4ed8;font-weight:600">{(english ? "Open the short guide" : "Otevřít krátký návod")} →</a></p>
            """;
    }
}
