using System.Text.RegularExpressions;
using ChRM.Domain.Common;

namespace ChRM.Domain.Chat;

/// <summary>Zpráva ve společném chatu kostela „Šalomounovo sloupoví“ – psát smí každý v kostele, i nečlen.</summary>
public sealed partial class ChatMessage : OrganizationScopedEntity
{
    public const int BodyMaxLength = 4000;
    public const int PassagesMaxLength = 1000;

    private ChatMessage()
    {
    }

    public string Body { get; private set; } = null!;

    public Guid AuthorPersonId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Koho zpráva označuje, s oddělovačem i na krajích („;id;id;“). V textu je na tom místě „@[id]“, jméno se doplní až při čtení.</summary>
    public string? Mentions { get; private set; }

    /// <summary>Lidé označení v textu („@[id]“).</summary>
    // Ukázka: regulární výraz vygenerovaný už při překladu ([GeneratedRegex]).
    public static IReadOnlyList<Guid> MentionedIn(string? body) =>
        [.. MentionPattern().Matches(body ?? string.Empty).Select(m => Guid.Parse(m.Groups[1].Value)).Distinct()];

    public static string ReplaceMentions(string body, Func<Guid, string> name) =>
        MentionPattern().Replace(body, m => name(Guid.Parse(m.Groups[1].Value)));

    public void Mention(IReadOnlyCollection<Guid> people)
    {
        ArgumentNullException.ThrowIfNull(people);
        Mentions = people.Count == 0 ? null : $";{string.Join(';', people.Select(p => p.ToString("D")))};";
    }

    [GeneratedRegex(@"@\[([0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12})\]", RegexOptions.CultureInvariant)]
    private static partial Regex MentionPattern();

    /// <summary>Patří do chatu u čtení Bible, ne do společného.</summary>
    public bool AboutBible { get; private set; }

    /// <summary>K čemu v Bibli zpráva je, s oddělovačem i na krajích („;JHN.3:16;PSA.23;“), ať jde hledat podle kapitoly.</summary>
    public string? Passages { get; private set; }

    /// <summary>V číslování které Bible úseky jsou.</summary>
    public string? Translation { get; private set; }

    public static ChatMessage Create(string body, Guid authorPersonId, DateTimeOffset now) => new()
    {
        Body = Guard.Required(body, BodyMaxLength, L.T("Text", "Text")),
        AuthorPersonId = authorPersonId,
        CreatedAt = now,
    };

    public static ChatMessage CreateAboutBible(string body, IReadOnlyCollection<string> passages, string? translation, Guid authorPersonId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(passages);
        var message = Create(body, authorPersonId, now);
        message.AboutBible = true;
        if (passages.Count > 0)
        {
            message.Passages = Guard.Required($";{string.Join(';', passages)};", PassagesMaxLength, L.T("Výběr veršů", "Selected verses"));
            message.Translation = translation;
        }

        return message;
    }
}
