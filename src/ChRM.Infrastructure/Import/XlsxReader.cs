using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using ChRM.Domain.Common;

namespace ChRM.Infrastructure.Import;

/// <summary>
/// První viditelný list z .xlsx (Google Sheets: Soubor → Stáhnout → Microsoft Excel) jako řádky textů.
/// Xlsx je ZIP s XML soubory; čte se proudově a s limity, takže ani podvržený soubor nezahltí paměť.
/// </summary>
internal static class XlsxReader
{
    private const long MaxPartSize = 100 * 1024 * 1024;
    private const int MaxSharedStrings = 200_000;

    public static bool IsXlsx(ReadOnlySpan<byte> start) => start.StartsWith("PK\u0003\u0004"u8);

    public static IReadOnlyList<string[]> Read(Stream stream, int maxRows, int maxColumns) =>
        ReadSheets(stream, 1, maxRows, maxColumns)[0];

    /// <summary>Prvních <paramref name="count"/> viditelných listů (může jich být míň, ale aspoň jeden).</summary>
    public static IReadOnlyList<IReadOnlyList<string[]>> ReadSheets(Stream stream, int count, int maxRows, int maxColumns)
    {
        try
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            var strings = ReadSharedStrings(zip);
            return [.. SheetPaths(zip, count).Select(path => ReadSheet(zip, path, strings, maxRows, maxColumns))];
        }
        catch (Exception e) when (e is InvalidDataException or XmlException or FormatException)
        {
            throw new DomainException(L.T(
                "Soubor nejde přečíst. Stáhni ho z Google Sheets znovu (Soubor → Stáhnout → Microsoft Excel).",
                "The file cannot be read. Download it from Google Sheets again (File → Download → Microsoft Excel)."));
        }
    }

    private static List<string> SheetPaths(ZipArchive zip, int count)
    {
        var relationIds = new List<string?>();
        using (var workbook = Open(zip, "xl/workbook.xml"))
        {
            while (relationIds.Count < count && workbook.Read())
            {
                if (IsElement(workbook, "sheet") && (workbook.GetAttribute("state") ?? "visible") == "visible")
                {
                    relationIds.Add(workbook.GetAttribute("id", "http://schemas.openxmlformats.org/officeDocument/2006/relationships"));
                }
            }
        }

        var targets = new Dictionary<string, string>(StringComparer.Ordinal);
        using var relations = Open(zip, "xl/_rels/workbook.xml.rels");
        while (relations.Read())
        {
            if (IsElement(relations, "Relationship") && relations.GetAttribute("Id") is { } id && relations.GetAttribute("Target") is { } target)
            {
                targets[id] = target.StartsWith('/') ? target[1..] : $"xl/{target}";
            }
        }

        List<string> paths = [.. relationIds.OfType<string>().Where(targets.ContainsKey).Select(id => targets[id])];
        return paths.Count > 0 ? paths : throw new InvalidDataException("No worksheet.");
    }

    private static List<string> ReadSharedStrings(ZipArchive zip)
    {
        var result = new List<string>();
        if (zip.GetEntry("xl/sharedStrings.xml") is null)
        {
            return result;
        }

        using var xml = Open(zip, "xl/sharedStrings.xml");
        while (xml.Read())
        {
            if (IsElement(xml, "si"))
            {
                if (result.Count >= MaxSharedStrings)
                {
                    throw new InvalidDataException("Too many strings.");
                }

                result.Add(ReadText(xml));
            }
        }

        return result;
    }

    private static List<string[]> ReadSheet(ZipArchive zip, string path, List<string> strings, int maxRows, int maxColumns)
    {
        var rows = new List<string[]>();
        using var xml = Open(zip, path);
        var cells = new List<string>();
        while (rows.Count < maxRows && xml.Read())
        {
            if (IsElement(xml, "row"))
            {
                cells.Clear();
            }
            else if (IsElement(xml, "c"))
            {
                var column = ColumnIndex(xml.GetAttribute("r")) ?? cells.Count;
                var value = ReadCell(xml, strings, isDateColumn: column == 0);
                if (column < maxColumns && value.Length > 0)
                {
                    while (cells.Count <= column)
                    {
                        cells.Add(string.Empty);
                    }

                    cells[column] = value.Trim();
                }
            }
            else if (xml.NodeType == XmlNodeType.EndElement && xml.LocalName == "row" && cells.Any(c => c.Length > 0))
            {
                rows.Add([.. cells]);
            }
        }

        return rows;
    }

    private static string ReadCell(XmlReader xml, List<string> strings, bool isDateColumn)
    {
        var type = xml.GetAttribute("t");
        if (xml.IsEmptyElement)
        {
            return string.Empty;
        }

        if (type == "inlineStr")
        {
            return ReadText(xml);
        }

        var depth = xml.Depth;
        var value = string.Empty;
        var insideValue = false; // <v>hodnota</v>; vedle může být <f>vzorec</f>
        while (xml.Read() && xml.Depth > depth)
        {
            if (xml.NodeType == XmlNodeType.Element)
            {
                insideValue = xml.LocalName == "v";
            }
            else if (insideValue && xml.NodeType == XmlNodeType.Text)
            {
                value = xml.Value;
            }
        }

        if (type == "s")
        {
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < strings.Count ? strings[index] : string.Empty;
        }

        // Datum je v Excelu počet dní od 30. 12. 1899; v prvním sloupci rozpisu je vždy datum.
        return isDateColumn && (type ?? "n") == "n"
               && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial is > 36_000 and < 74_000
            ? DateOnly.FromDateTime(DateTime.FromOADate(serial)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : value;
    }

    /// <summary>Text z &lt;si&gt; / &lt;is&gt;, i když je rozdělený na kousky s různým formátem.</summary>
    private static string ReadText(XmlReader xml)
    {
        if (xml.IsEmptyElement)
        {
            return string.Empty;
        }

        var depth = xml.Depth;
        var builder = new StringBuilder();
        while (xml.Read() && xml.Depth > depth)
        {
            if (xml.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA)
            {
                builder.Append(xml.Value);
            }
        }

        return builder.ToString();
    }

    private static int? ColumnIndex(string? reference)
    {
        var index = 0;
        foreach (var ch in reference ?? string.Empty)
        {
            if (ch is < 'A' or > 'Z')
            {
                break;
            }

            index = (index * 26) + (ch - 'A' + 1);
        }

        return index == 0 ? null : index - 1;
    }

    private static bool IsElement(XmlReader xml, string name) => xml.NodeType == XmlNodeType.Element && xml.LocalName == name;

    private static XmlReader Open(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path) ?? throw new InvalidDataException($"Missing {path}.");
        return XmlReader.Create(entry.Open(), new XmlReaderSettings
        {
            CloseInput = true,
            DtdProcessing = DtdProcessing.Prohibit,
            MaxCharactersInDocument = MaxPartSize,
        });
    }
}
