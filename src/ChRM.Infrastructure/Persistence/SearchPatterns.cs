namespace ChRM.Infrastructure.Persistence;

/// <summary>
/// Vzor pro LIKE „obsahuje“ – znaky % a _ z hledaného textu se escapují, aby nefungovaly jako zástupné znaky.
/// Escape znak je „!“, ne „\“ – zpětné lomítko má v MySQL řetězcích zvláštní význam.
/// </summary>
internal static class SearchPatterns
{
    public const string Escape = "!";

    public static string Contains(string term) =>
        "%" + term.Replace(Escape, Escape + Escape, StringComparison.Ordinal)
            .Replace("%", Escape + "%", StringComparison.Ordinal)
            .Replace("_", Escape + "_", StringComparison.Ordinal) + "%";
}
