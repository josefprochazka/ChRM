using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal static class ConditionalUniqueIndex
{
    /// <summary>
    /// Ukázka: MySQL nemá filtrované (částečné) indexy. Náhrada: uložený počítaný sloupec, který je 1, když
    /// podmínka platí, jinak NULL – a unikátní index přes něj. MySQL v unikátním indexu NULL hodnoty neporovnává,
    /// takže unikátnost platí jen pro řádky splňující podmínku (např. „aktivní členství“).
    /// </summary>
    public static void HasUniqueIndexWhere<TEntity>(
        this EntityTypeBuilder<TEntity> builder, string flagColumn, string conditionSql, params string[] columns)
        where TEntity : class
    {
        builder.Property<int?>(flagColumn).HasComputedColumnSql($"(CASE WHEN {conditionSql} THEN 1 END)", stored: true);
        builder.HasIndex([.. columns, flagColumn]).IsUnique();
    }
}
