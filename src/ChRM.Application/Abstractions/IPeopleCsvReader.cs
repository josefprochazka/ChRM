namespace ChRM.Application.Abstractions;

/// <summary>Čte CSV (export z Google Sheets) do surových řádků. Význam hodnot řeší ImportPlanner.</summary>
public interface IPeopleCsvReader
{
    Task<IReadOnlyList<CsvPersonRow>> ReadAsync(Stream csv, CancellationToken cancellationToken);
}

/// <param name="RowNumber">Číslo řádku v souboru (hlavička = 1) – pro srozumitelné hlášení chyb.</param>
public sealed record CsvPersonRow(
    int RowNumber,
    string? FirstName,
    string? LastName,
    string? Email,
    string? Membership,
    string? FirstVisit);

/// <summary>
/// Načte tabulku ze souboru XLSX nebo CSV (export z Google Sheets) nebo z textu vloženého přes schránku
/// (zkopírované buňky = oddělené tabulátorem). Oddělovač pozná sám.
/// </summary>
public interface ITableReader
{
    IReadOnlyList<string[]> Read(string text);

    Task<IReadOnlyList<string[]>> ReadAsync(Stream stream, CancellationToken cancellationToken);

    /// <summary>Prvních pár viditelných listů z XLSX (prázdné řádky vynechané).</summary>
    Task<IReadOnlyList<IReadOnlyList<string[]>>> ReadSheetsAsync(Stream stream, int count, CancellationToken cancellationToken);
}
