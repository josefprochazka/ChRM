namespace ChRM.Application.Authorization;

/// <summary>
/// Sekce aplikace omezené na službu (štítek), ne na roli. Klíč = sekce, hodnota = kód služby.
/// </summary>
public static class ServiceSections
{
    public const string Music = "music";

    public const string MusicianServiceCode = Domain.Services.WellKnownServices.Musician;

    public static IReadOnlyDictionary<string, string> RequiredServiceCodes { get; } = new Dictionary<string, string>
    {
        [Music] = MusicianServiceCode,
    };
}
