namespace ChRM.Infrastructure.Persistence;

/// <summary>Vzor pro ILIKE „obsahuje“ – znaky % a _ z hledaného textu se escapují, aby nefungovaly jako zástupné znaky.</summary>
internal static class SearchPatterns
{
    public const string Escape = "\\";

    public static string Contains(string term) =>
        "%" + term.Replace(Escape, Escape + Escape, StringComparison.Ordinal)
            .Replace("%", Escape + "%", StringComparison.Ordinal)
            .Replace("_", Escape + "_", StringComparison.Ordinal) + "%";
}
