using System.Globalization;

namespace ChRM.Domain.Common;

/// <summary>
/// Texty pro uživatele ve dvou jazycích (čeština, angličtina). Jazyk určuje <see cref="CultureInfo.CurrentUICulture"/>,
/// kterou API nastaví podle hlavičky Accept-Language (přepínač jazyka ve webu).
/// </summary>
// Ukázka: lokalizace bez resource souborů – oba texty stojí vedle sebe, takže žádný nechybí a v kódu je hned vidět význam.
public static class L
{
    public static bool IsEnglish =>
        string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "en", StringComparison.OrdinalIgnoreCase);

    public static string T(string cs, string en) => IsEnglish ? en : cs;
}
