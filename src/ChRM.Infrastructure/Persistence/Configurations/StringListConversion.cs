using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal static class StringListConversion
{
    private static readonly ValueComparer<List<string>> Comparer = new(
        (a, b) => a!.SequenceEqual(b!),
        list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode(StringComparison.Ordinal))),
        list => list.ToList());

    /// <summary>
    /// Krátký seznam textů (role, moduly) jako JSON pole v jednom sloupci – žádná další tabulka.
    /// Provider MySQL neumí primitivní kolekce EF Core, proto ruční převod. V dotazech se podle obsahu
    /// nefiltruje (seznamy jsou malé, filtruje se až v paměti).
    /// </summary>
    public static PropertyBuilder<List<string>> HasStringListConversion(this PropertyBuilder<List<string>> property, int maxLength = 500) =>
        property
            .HasConversion(
                list => JsonSerializer.Serialize(list, (JsonSerializerOptions?)null),
                json => JsonSerializer.Deserialize<List<string>>(json, (JsonSerializerOptions?)null) ?? new List<string>(),
                Comparer)
            .HasMaxLength(maxLength);
}
