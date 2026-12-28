using System.Globalization;
using System.Text;
using ChRM.Application.Abstractions;
using CsvHelper;
using CsvHelper.Configuration;

namespace ChRM.Infrastructure.Import;

/// <summary>
/// Tabulka ze souboru XLSX nebo CSV (Google Sheets: Soubor → Stáhnout) nebo z vložených buněk (Ctrl+C v sheetu = tabulátory).
/// </summary>
internal sealed class TableReader : ITableReader
{
    public const int MaxRows = 2000;
    public const int MaxColumns = 60;

    private static readonly string[] Delimiters = ["\t", ";", ","];

    public IReadOnlyList<string[]> Read(string text)
    {
        using var reader = new StringReader(text ?? string.Empty);
        return Parse(reader, DetectDelimiter(text ?? string.Empty));
    }

    public async Task<IReadOnlyList<string[]>> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        if (XlsxReader.IsXlsx(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 4))))
        {
            return XlsxReader.Read(buffer, MaxRows, MaxColumns);
        }

        using var reader = new StreamReader(buffer, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var text = await reader.ReadToEndAsync(cancellationToken);
        return Read(text);
    }

    public async Task<IReadOnlyList<IReadOnlyList<string[]>>> ReadSheetsAsync(Stream stream, int count, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        return XlsxReader.ReadSheets(buffer, count, MaxRows, MaxColumns);
    }

    private static string DetectDelimiter(string text)
    {
        var firstLine = text.Split('\n', 2)[0];
        return Delimiters
            .OrderByDescending(d => firstLine.Split(d).Length)
            .First();
    }

    private static List<string[]> Parse(TextReader reader, string delimiter)
    {
        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = delimiter,
            HasHeaderRecord = false,
            TrimOptions = TrimOptions.Trim,
            MissingFieldFound = null,
            BadDataFound = null,
            IgnoreBlankLines = true,
        };
        using var csv = new CsvParser(reader, config);
        var rows = new List<string[]>();
        while (csv.Read() && rows.Count < MaxRows)
        {
            var record = csv.Record ?? [];
            rows.Add(record.Length > MaxColumns ? record[..MaxColumns] : record);
        }

        return rows;
    }
}
