namespace ChRM.Infrastructure.Persistence.Configurations;

internal static class ChrmCollations
{
    // Ukázka: kolace sloupce v PostgreSQL (ICU) – české řazení jmen („ch“ až po „h“, „Č“ hned po „C“).
    // Hledání bez diakritiky řeší funkce unaccent v dotazu (viz SearchPatterns).
    public const string Czech = "cs-x-icu";
}
