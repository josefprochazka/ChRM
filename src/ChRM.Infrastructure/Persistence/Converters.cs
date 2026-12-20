using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ChRM.Infrastructure.Persistence;

/// <summary>DateOnly ↔ DateTime (MySQL sloupec date).</summary>
internal sealed class DateOnlyConverter() : ValueConverter<DateOnly, DateTime>(
    date => date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified),
    value => DateOnly.FromDateTime(value));

/// <summary>DateTimeOffset ↔ DateTime v UTC (MySQL nemá typ s časovou zónou; aplikace pracuje v UTC).</summary>
internal sealed class UtcDateTimeOffsetConverter() : ValueConverter<DateTimeOffset, DateTime>(
    value => value.UtcDateTime,
    value => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)));
