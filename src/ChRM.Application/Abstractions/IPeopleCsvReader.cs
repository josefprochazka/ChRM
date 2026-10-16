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
