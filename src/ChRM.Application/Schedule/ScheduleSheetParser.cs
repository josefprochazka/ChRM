using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ChRM.Domain.Schedule;

namespace ChRM.Application.Schedule;

/// <summary>
/// Rozumí tabulce z Google Sheetu „Rozpis nedělních služeb“: první sloupec datum, další sloupce služby.
/// V buňkách s lidmi pozná jména („Hugo + Iva + Jana“, „Bára a Cyril“, „Adam K.“) a odliší poznámky („St: Dan“).
/// Čistá logika bez databáze → snadno se testuje.
/// </summary>
internal static partial class ScheduleSheetParser
{
    private const int MinHeaderMatchLength = 4;

    public sealed record ColumnMapping(int Index, string Header, Guid? ExistingColumnId, string Name, ScheduleColumnKind Kind);

    public sealed record ParsedRow(DateOnly Date, IReadOnlyDictionary<int, string> Cells);

    public sealed record ParsedSheet(IReadOnlyList<ColumnMapping> Columns, IReadOnlyList<ParsedRow> Rows, IReadOnlyList<string> Warnings);

    /// <summary>Jména a poznámka z jedné buňky.</summary>
    public sealed record CellNames(IReadOnlyList<string> Names, string? Note);

    public static ParsedSheet Parse(IReadOnlyList<string[]> table, IReadOnlyList<(Guid Id, string Name)> existingColumns, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(table);
        var warnings = new List<string>();
        if (table.Count < 2)
        {
            throw new DomainException(L.T(
                "Tabulka je prázdná – vlož i řádek s nadpisy sloupců.",
                "The table is empty – include the header row too."));
        }

        var header = table[0];
        var columns = new List<ColumnMapping>();
        for (var index = 1; index < header.Length; index++)
        {
            var title = header[index].Trim();
            if (title.Length == 0)
            {
                continue;
            }

            var existing = existingColumns.FirstOrDefault(c => HeaderMatches(title, c.Name));
            columns.Add(existing.Id != Guid.Empty
                ? new ColumnMapping(index, title, existing.Id, existing.Name, ScheduleColumnKind.People)
                : new ColumnMapping(index, title, null, ShortenHeader(title), GuessKind(title)));
        }

        var rows = new List<ParsedRow>();
        DateOnly? previous = null;
        for (var rowIndex = 1; rowIndex < table.Count; rowIndex++)
        {
            var row = table[rowIndex];
            if (row.Length == 0 || row.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var date = ParseDate(row[0], previous ?? today);
            if (date is null)
            {
                warnings.Add(L.T(
                    $"Řádek {rowIndex + 1}: „{row[0]}“ není datum – přeskočeno.",
                    $"Row {rowIndex + 1}: “{row[0]}” is not a date – skipped."));
                continue;
            }

            previous = date;
            var cells = new Dictionary<int, string>();
            foreach (var column in columns.Where(c => c.Index < row.Length))
            {
                var value = row[column.Index].Trim();
                if (value.Length > 0)
                {
                    cells[column.Index] = value;
                }
            }

            rows.Add(new ParsedRow(date.Value, cells));
        }

        return new ParsedSheet(columns, rows, warnings);
    }

    /// <summary>
    /// Jeden vložený řádek doplní nadpisy sloupců: buď je má u sebe (vložené i s nadpisy), nebo se vezmou ty zapamatované.
    /// </summary>
    public static IReadOnlyList<string[]> WithHeader(IReadOnlyList<string[]> rows, IReadOnlyList<string[]> header, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(header);
        var hasOwnHeader = rows.Count > 0 && rows[0].Length > 0 && ParseDate(rows[0][0], today) is null;
        if (hasOwnHeader)
        {
            return rows;
        }

        return header.Count == 1 && header[0].Length > 1 && ParseDate(header[0][0], today) is null
            ? [header[0], .. rows]
            : throw new DomainException(L.T(
                "Vlož i řádek s nadpisy sloupců (jeden řádek, první sloupec Datum).",
                "Paste the row with column titles too (one row, the first column is the date)."));
    }

    /// <summary>
    /// Rozdělí buňku na jména. Když v ní je něco víc než jména (St:, poznámka v závorce, „besídka“),
    /// vrátí i celý text jako poznámku, ať se nic neztratí.
    /// </summary>
    public static CellNames SplitNames(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        var complex = false;

        var withoutBrackets = Brackets().Replace(raw, _ =>
        {
            complex = true;
            return " ";
        });

        var names = new List<string>();
        foreach (var part in Separators().Split(GroupStart().Replace(withoutBrackets, ", ")))
        {
            var token = part.Trim().Trim('.', '-', '–', ' ');
            if (token.Length == 0)
            {
                continue;
            }

            // „St: Dan“ → jméno Dan, ale buňka má poznámku.
            var prefix = LabelPrefix().Match(token);
            if (prefix.Success)
            {
                complex = true;
                token = token[prefix.Length..].Trim();
            }

            // „Adam K.“ – tečku za iniciálou vrátíme zpět.
            if (raw.Contains(token + ".", StringComparison.Ordinal) && InitialEnding().IsMatch(token))
            {
                token += ".";
            }

            if (LooksLikeName(token))
            {
                names.Add(token);
            }
            else
            {
                complex = true;
            }
        }

        return new CellNames(names.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), complex ? raw.Trim() : null);
    }

    public static DateOnly? ParseDate(string? value, DateOnly reference)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var iso))
        {
            return iso;
        }

        // 23.8.2026, 23. 8. 2026, 23.8.26, 23.8. (bez roku), případně s dnem v týdnu („ne 23.8.“).
        var match = CzechDate().Match(text);
        if (match.Success)
        {
            var day = int.Parse(match.Groups["d"].Value, CultureInfo.InvariantCulture);
            var month = int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture);
            int year;
            if (match.Groups["y"].Success)
            {
                year = int.Parse(match.Groups["y"].Value, CultureInfo.InvariantCulture);
                year = year < 100 ? 2000 + year : year;
            }
            else
            {
                // Bez roku: navazuje na předchozí řádek (přes Nový rok přeskočí do dalšího roku).
                year = month < reference.Month - 6 ? reference.Year + 1 : reference.Year;
            }

            return IsValid(year, month, day) ? new DateOnly(year, month, day) : null;
        }

        // Anglický export: 8/23/2026
        var us = UsDate().Match(text);
        if (us.Success)
        {
            var month = int.Parse(us.Groups["m"].Value, CultureInfo.InvariantCulture);
            var day = int.Parse(us.Groups["d"].Value, CultureInfo.InvariantCulture);
            var year = int.Parse(us.Groups["y"].Value, CultureInfo.InvariantCulture);
            return IsValid(year, month, day) ? new DateOnly(year, month, day) : null;
        }

        return null;
    }

    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return Whitespace().Replace(builder.ToString(), " ");
    }

    private static bool HeaderMatches(string header, string columnName)
    {
        var h = HeaderKey(header);
        var c = HeaderKey(columnName);
        return h == c
               || (c.Length >= MinHeaderMatchLength && h.StartsWith(c, StringComparison.Ordinal))
               || (h.Length >= MinHeaderMatchLength && c.StartsWith(h, StringComparison.Ordinal));
    }

    /// <summary>Klíč pro porovnání hlaviček: bez diakritiky a interpunkce, zkratky rozepsané („Příběh St“ = „Příběh – starší“).</summary>
    private static string HeaderKey(string value)
    {
        var words = Normalize(value)
            .Split([' ', '-', '–', '—', ',', '.', '/', '(', ')', ':'], StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word switch
            {
                "st" => "starsi",
                "ml" => "mladsi",
                _ => word,
            });
        return string.Join(' ', words);
    }

    /// <summary>„První píseň – Kdo je Bůh?“ → „První píseň“ (zbytek patří do popisku).</summary>
    private static string ShortenHeader(string header)
    {
        var dash = header.IndexOfAny(['–', '—']);
        var name = dash > 0 ? header[..dash].Trim() : header;
        return name.Length > ScheduleColumn.NameMaxLength ? name[..ScheduleColumn.NameMaxLength] : name;
    }

    private static ScheduleColumnKind GuessKind(string header)
    {
        var normalized = Normalize(header);
        string[] textHints = ["pisn", "pisen", "pribeh", "song", "story", "text", "poznam", "note", "tema", "cteni"];
        return textHints.Any(h => normalized.Contains(h, StringComparison.Ordinal)) ? ScheduleColumnKind.Text : ScheduleColumnKind.People;
    }

    // Zkratky skupin dětí z buněk jako „St + Ml SPOJENÍ – besídka“ – vypadají jako jméno, ale nejsou to lidé.
    private static readonly HashSet<string> GroupLabels = new(StringComparer.OrdinalIgnoreCase) { "St", "Ml", "Starší", "Mladší", "Starsi", "Mladsi" };

    private static bool LooksLikeName(string token) => token.Length <= 40 && !GroupLabels.Contains(token) && Name().IsMatch(token);

    private static bool IsValid(int year, int month, int day) =>
        year is >= 2000 and <= 2100 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month);

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Brackets();

    // „St: Dan Ml: Eva“ – druhá skupina začíná bez oddělovače.
    [GeneratedRegex(@"\s+(?=(?:st|ml)\s*:)", RegexOptions.IgnoreCase)]
    private static partial Regex GroupStart();

    // Oddělovače lidí: čárka, plus, &, lomítko, středník, „ a “, „ and “.
    [GeneratedRegex(@"\s*(?:,|\+|&|/|;|\s+a\s+|\s+and\s+)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex Separators();

    [GeneratedRegex(@"^\p{L}{1,4}\s*:\s*")]
    private static partial Regex LabelPrefix();

    [GeneratedRegex(@"\s\p{Lu}$")]
    private static partial Regex InitialEnding();

    // Jedno nebo dvě slova s velkým písmenem, druhé slovo může být iniciála s tečkou („Adam K.“).
    [GeneratedRegex(@"^\p{Lu}[\p{Ll}'’-]+(\s+\p{Lu}(?:[\p{Ll}'’-]+|\.))?$")]
    private static partial Regex Name();

    [GeneratedRegex(@"(?<d>\d{1,2})\.\s*(?<m>\d{1,2})\.\s*(?<y>\d{2,4})?")]
    private static partial Regex CzechDate();

    [GeneratedRegex(@"^(?<m>\d{1,2})/(?<d>\d{1,2})/(?<y>\d{4})$")]
    private static partial Regex UsDate();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}

/// <summary>Párování jmen z rozpisu na lidi v kostele: přezdívka, celé jméno, „Jméno P.“, nebo jen křestní jméno, je-li jednoznačné.</summary>
internal sealed class PersonNameMatcher
{
    private readonly Dictionary<string, List<Guid>> _byNickname = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Guid>> _byFullName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Guid>> _byInitial = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Guid>> _byFirstName = new(StringComparer.Ordinal);

    public PersonNameMatcher(IEnumerable<(Guid Id, string FirstName, string LastName)> people)
    {
        ArgumentNullException.ThrowIfNull(people);
        foreach (var (id, firstName, lastName) in people)
        {
            Add(id, firstName, lastName);
        }
    }

    public void Add(Guid id, string firstName, string lastName)
    {
        var first = ScheduleSheetParser.Normalize(firstName);
        var last = ScheduleSheetParser.Normalize(lastName);
        Append(_byFullName, last.Length == 0 ? first : $"{first} {last}", id);
        if (last.Length > 0)
        {
            Append(_byInitial, $"{first} {last[0]}.", id);
        }

        // „Anna Marie“ se v rozpisu píše jen jako „Anna“.
        Append(_byFirstName, first.Split(' ')[0], id);
    }

    public void AddNickname(Guid id, string nickname) => Append(_byNickname, ScheduleSheetParser.Normalize(nickname), id);

    /// <summary>Najde člověka podle jména. Nejednoznačné nebo neznámé jméno → null.</summary>
    public Guid? Match(string name)
    {
        var normalized = ScheduleSheetParser.Normalize(name);
        foreach (var index in new[] { _byNickname, _byFullName, _byInitial })
        {
            if (index.TryGetValue(normalized, out var ids) && ids.Count == 1)
            {
                return ids[0];
            }
        }

        return !normalized.Contains(' ', StringComparison.Ordinal) && _byFirstName.TryGetValue(normalized, out var byFirst) && byFirst.Count == 1
            ? byFirst[0]
            : null;
    }

    private static void Append(Dictionary<string, List<Guid>> index, string key, Guid id)
    {
        if (!index.TryGetValue(key, out var list))
        {
            index[key] = list = [];
        }

        if (!list.Contains(id))
        {
            list.Add(id);
        }
    }
}
