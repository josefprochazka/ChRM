using System.Globalization;
using System.Text;

namespace ChRM.Application.Churches;

/// <summary>
/// Porovnání jmen pro „Nejste to vy?“ – bez diakritiky a velikosti písmen. Ve sboru se lidé často znají
/// jen křestním jménem (v rozpisu je „Dan“), proto stačí shoda křestního jména a počátečního písmene příjmení.
/// </summary>
public static class PersonNameMatcher
{
    public static IReadOnlyList<string> Split(string? name) =>
        [.. (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Normalize)];

    /// <summary>
    /// Shoda: některé zadané slovo = křestní jméno. Když má osoba příjmení a zadaná jsou aspoň dvě slova,
    /// musí jiné zadané slovo začínat stejným písmenem jako příjmení („Jan Novák“ najde „Jan N.“ i „Jan Novák“).
    /// </summary>
    public static bool Matches(IReadOnlyList<string> words, string firstName, string lastName)
    {
        ArgumentNullException.ThrowIfNull(words);
        var first = Normalize(firstName);
        var index = IndexOf(words, first);
        if (index < 0)
        {
            return false;
        }

        var last = Normalize(lastName);
        if (last.Length == 0 || words.Count < 2)
        {
            return true;
        }

        return words.Where((_, i) => i != index).Any(w => w.Length > 0 && w[0] == last[0]);
    }

    /// <summary>Jméno a iniciála příjmení – dost na poznání sebe sama, málo na vypsání celého seznamu.</summary>
    public static string Display(string firstName, string lastName) =>
        string.IsNullOrEmpty(lastName) ? firstName : $"{firstName} {lastName[..1]}.";

    public static string Normalize(string? value)
    {
        var decomposed = (value ?? string.Empty).Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
        {
            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    private static int IndexOf(IReadOnlyList<string> words, string value)
    {
        for (var i = 0; i < words.Count; i++)
        {
            if (words[i] == value)
            {
                return i;
            }
        }

        return -1;
    }
}
