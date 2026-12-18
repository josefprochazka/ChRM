namespace ChRM.Domain.Common;

internal static class Guard
{
    public static string Required(string? value, int maxLength, string field)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException(L.T($"{field}: hodnota je povinná.", $"{field}: value is required."));
        }

        return trimmed.Length > maxLength
            ? throw new DomainException(L.T($"{field}: nejvýše {maxLength} znaků.", $"{field}: at most {maxLength} characters."))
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
            ? throw new DomainException(L.T($"{field}: nejvýše {maxLength} znaků.", $"{field}: at most {maxLength} characters."))
            : trimmed;
    }
}
