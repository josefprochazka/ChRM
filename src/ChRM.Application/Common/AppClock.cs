using Microsoft.Extensions.Options;

namespace ChRM.Application.Common;

public interface IAppClock
{
    DateTimeOffset Now { get; }

    /// <summary>Dnešní datum v časové zóně společenství (server v Azure běží v UTC).</summary>
    DateOnly Today { get; }
}

public sealed class AppOptions
{
    public const string SectionName = "App";

    /// <summary>Veřejná adresa aplikace – pro odkazy v e-mailech (pozvánka, reset hesla).</summary>
    public string PublicBaseUrl { get; set; } = "http://localhost:5173";

    public string TimeZone { get; set; } = "Europe/Prague";

    /// <summary>
    /// Nový kostel smí založit jen správce platformy (ostatní se přidávají pozvánkou).
    /// Zapnuté na serveru jednoho sboru; při otevření pro další církve vypnout.
    /// </summary>
    public bool OnlyPlatformAdminCreatesChurches { get; set; }
}

// Ukázka: TimeProvider (.NET 8+) místo DateTime.Now – čas je závislost, v testech se podstrčí pevné datum.
internal sealed class AppClock(TimeProvider timeProvider, IOptions<AppOptions> options) : IAppClock
{
    private readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);

    public DateTimeOffset Now => timeProvider.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Now, _timeZone).DateTime);
}
