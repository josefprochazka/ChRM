namespace ChRM.Infrastructure.Persistence.Configurations;

internal static class ChrmCollations
{
    // Ukázka: kolace sloupců v MySQL 8.
    // Jména a názvy: české řazení („ch“ až po „h“, „Č“ hned po „C“).
    public const string Czech = "utf8mb4_cs_0900_ai_ci";

    // Vše ostatní (tokeny, kódy pozvánek, hashe, e-maily…): přesná shoda. Výchozí kolace serveru (ai_ci) by
    // jinak brala „aB“ a „Ab“ jako stejnou hodnotu – i v unikátních indexech.
    public const string Exact = "utf8mb4_0900_bin";

    // Pro hledání: obecná kolace bez diakritiky a velikosti písmen. Česká kolace bere Š, Č, Ř, Ž jako
    // samostatná písmena, takže „sarka“ by nenašlo „Šárka“ – při hledání se proto porovnává v této.
    public const string Search = "utf8mb4_0900_ai_ci";
}
