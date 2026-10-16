namespace ChRM.Domain.Common;

internal static class Guard
{
    public static string Required(string? value, int maxLength, string field)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException($"{field}: hodnota je povinná.");
        }

        return trimmed.Length > maxLength
            ? throw new DomainException($"{field}: nejvýše {maxLength} znaků.")
            : trimmed;
    }

    public static string? Optional(string? value, int maxLength, string field)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length > maxLength
            ? throw new DomainException($"{field}: nejvýše {maxLength} znaků.")
            : trimmed;
    }
}
