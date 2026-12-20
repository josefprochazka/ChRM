using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ChRM.Infrastructure.Persistence;

/// <summary>
/// Oficiální MySQL provider při migracích ignoruje kolaci sloupců z modelu (UseCollation). Po migraci proto
/// porovnáme skutečné kolace (information_schema) s modelem a rozdíly opravíme přes ALTER TABLE … MODIFY.
/// Idempotentní – když je vše v pořádku, neudělá nic. Funguje i pro sloupce z budoucích migrací.
/// </summary>
internal static class CollationReconciler
{
    public static async Task<int> ReconcileAsync(ChrmDbContext db, CancellationToken cancellationToken)
    {
        // Kolace nejsou v runtime modelu, jen v design-time modelu.
        var expected = ExpectedCollations(db.GetService<IDesignTimeModel>().Model);
        if (expected.Count == 0)
        {
            return 0;
        }

        var connection = db.Database.GetDbConnection();
        var openedHere = connection.State != System.Data.ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            var fixes = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            await using (var query = connection.CreateCommand())
            {
                query.CommandText =
                    "SELECT TABLE_NAME, COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLLATION_NAME, COLUMN_DEFAULT " +
                    "FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND COLLATION_NAME IS NOT NULL";
                await using var reader = await query.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    var table = reader.GetString(0);
                    var column = reader.GetString(1);
                    if (!expected.TryGetValue((table, column), out var collation) || reader.GetString(4) == collation)
                    {
                        continue;
                    }

                    if (!await reader.IsDBNullAsync(5, cancellationToken))
                    {
                        // MODIFY by výchozí hodnotu zahodil – raději selhat nahlas, ať se to řeší vědomě.
                        throw new InvalidOperationException($"Sloupec {table}.{column} má výchozí hodnotu – kolaci je nutné nastavit ručně v migraci.");
                    }

                    var nullability = reader.GetString(3) == "YES" ? "NULL" : "NOT NULL";
                    if (!fixes.TryGetValue(table, out var list))
                    {
                        fixes[table] = list = [];
                    }

                    list.Add($"MODIFY `{column}` {reader.GetString(2)} COLLATE {collation} {nullability}");
                }
            }

            foreach (var (table, modifications) in fixes)
            {
                await using var alter = connection.CreateCommand();
                alter.CommandText = $"ALTER TABLE `{table}` {string.Join(", ", modifications)}";
                await alter.ExecuteNonQueryAsync(cancellationToken);
            }

            return fixes.Values.Sum(f => f.Count);
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static Dictionary<(string Table, string Column), string> ExpectedCollations(IModel model)
    {
        var result = new Dictionary<(string, string), string>();
        foreach (var entityType in model.GetEntityTypes())
        {
            if (entityType.GetTableName() is not { } table)
            {
                continue;
            }

            var store = StoreObjectIdentifier.Table(table, entityType.GetSchema());
            foreach (var property in entityType.GetProperties())
            {
                if (property.GetCollation() is { } collation
                    && property.GetComputedColumnSql() is null
                    && property.GetColumnName(store) is { } column)
                {
                    result[(table, column)] = collation;
                }
            }
        }

        return result;
    }
}
