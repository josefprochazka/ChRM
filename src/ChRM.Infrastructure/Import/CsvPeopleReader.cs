using System.Globalization;
using System.Text;
using ChRM.Application.Abstractions;
using ChRM.Domain.Common;
using CsvHelper;
using CsvHelper.Configuration;

namespace ChRM.Infrastructure.Import;

/// <summary>
/// Čte CSV exportované z Google Sheets (čárka) i z českého Excelu (středník).
/// Hlavičky poznává česky i anglicky, s diakritikou i bez.
/// </summary>
internal sealed class CsvPeopleReader : IPeopleCsvReader
{
    public const int MaxRows = 5000;

    private static readonly Dictionary<string, string[]> HeaderAliases = new()
    {
        ["first"] = ["jmeno", "krestni jmeno", "first name", "firstname", "given name"],
        ["last"] = ["prijmeni", "last name", "lastname", "surname", "family name"],
        ["email"] = ["e-mail", "email", "mail", "e-mailova adresa", "email address"],
        ["membership"] = ["clen", "clenstvi", "clen/neclen", "membership", "member"],
        ["firstVisit"] = ["prvni navsteva", "prvni prichod", "datum prichodu", "prisel", "first visit", "firstvisit"],
    };

    public async Task<IReadOnlyList<CsvPersonRow>> ReadAsync(Stream csv, CancellationToken cancellationToken)
    {
        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            DetectDelimiter = true,
            DetectDelimiterValues = [",", ";", "\t"],
            TrimOptions = TrimOptions.Trim,
            MissingFieldFound = null,
            BadDataFound = null,
        };

        using var reader = new StreamReader(csv, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        using var parser = new CsvReader(reader, config);

        if (!await parser.ReadAsync() || !parser.ReadHeader())
        {
            throw new DomainException("Soubor je prázdný.");
        }

        var columns = MapColumns(parser.HeaderRecord ?? []);
        if (!columns.ContainsKey("first") || !columns.ContainsKey("last"))
        {
            throw new DomainException("CSV musí mít sloupce Jméno a Příjmení.");
        }

        var rows = new List<CsvPersonRow>();
        while (await parser.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (rows.Count >= MaxRows)
            {
                throw new DomainException($"Soubor může mít nejvýše {MaxRows} řádků.");
            }

            var row = new CsvPersonRow(
                parser.Parser.Row,
                Field(parser, columns, "first"),
                Field(parser, columns, "last"),
                Field(parser, columns, "email"),
                Field(parser, columns, "membership"),
                Field(parser, columns, "firstVisit"));

            if (row is { FirstName: null, LastName: null, Email: null })
            {
                continue; // prázdný řádek
            }

            rows.Add(row);
        }

        return rows;
    }

    private static Dictionary<string, int> MapColumns(string[] headers)
    {
        var map = new Dictionary<string, int>();
        for (var i = 0; i < headers.Length; i++)
        {
            var header = Simplify(headers[i]);
            foreach (var (key, aliases) in HeaderAliases)
            {
                if (!map.ContainsKey(key) && aliases.Contains(header))
                {
                    map[key] = i;
                }
            }
        }

        return map;
    }

    private static string? Field(CsvReader parser, Dictionary<string, int> columns, string key)
    {
        if (!columns.TryGetValue(key, out var index))
        {
            return null;
        }

        var value = parser.GetField(index);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string Simplify(string value)
    {
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        return new string([.. decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)]);
    }
}
