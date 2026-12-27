using System.Globalization;
using System.Text;

namespace ChRM.Application.Schedule;

/// <summary>
/// Kalendář ve formátu iCalendar (RFC 5545). Telefon nebo Google Kalendář si ho odebírá podle odkazu
/// a služby se v něm objeví samy – nikdo je nemusí přepisovat.
/// </summary>
// Ukázka: ruční zápis jednoduchého standardního formátu – bez knihovny, s escapováním a lámáním řádků podle RFC.
public static class CalendarWriter
{
    private const int MaxLineLength = 75;

    public static string Write(string calendarName, IEnumerable<MyDutyDto> duties, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(duties);
        var builder = new StringBuilder();
        Line(builder, "BEGIN:VCALENDAR");
        Line(builder, "VERSION:2.0");
        Line(builder, "PRODID:-//ChRM//Rozpis sluzeb//CS");
        Line(builder, "CALSCALE:GREGORIAN");
        Line(builder, "METHOD:PUBLISH");
        Line(builder, "X-WR-CALNAME:" + Escape(calendarName));
        Line(builder, "X-PUBLISHED-TTL:PT6H");

        var stamp = now.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        foreach (var duty in duties.Where(d => !d.Declined))
        {
            var name = duty.Band is null ? duty.ColumnName : $"{L.T("Kapela", "Band")}: {duty.Band}";
            var summary = duty.DayTitle is null ? name : $"{name} – {duty.DayTitle}";
            var description = new List<string>();
            if (duty.Text is not null)
            {
                description.Add(duty.Text);
            }

            if (duty.With.Count > 0)
            {
                description.Add(L.T("Spolu s: ", "Together with: ") + string.Join(", ", duty.With.Select(p => p.ShownAs ?? $"{p.FirstName} {p.LastName}".Trim())));
            }

            Line(builder, "BEGIN:VEVENT");
            Line(builder, $"UID:{duty.Date:yyyyMMdd}-{duty.ColumnId:N}@chrm");
            Line(builder, "DTSTAMP:" + stamp);
            Line(builder, "DTSTART;VALUE=DATE:" + duty.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            Line(builder, "DTEND;VALUE=DATE:" + duty.Date.AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            Line(builder, "SUMMARY:" + Escape(summary));
            if (description.Count > 0)
            {
                Line(builder, "DESCRIPTION:" + Escape(string.Join("\n", description)));
            }

            Line(builder, "TRANSP:TRANSPARENT");
            Line(builder, "END:VEVENT");
        }

        Line(builder, "END:VCALENDAR");
        return builder.ToString();
    }

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace(";", "\\;", StringComparison.Ordinal)
            .Replace(",", "\\,", StringComparison.Ordinal)
            .Replace("\r\n", "\\n", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);

    /// <summary>Řádky delší než 75 znaků se lámou (pokračování začíná mezerou).</summary>
    private static void Line(StringBuilder builder, string line)
    {
        var position = 0;
        while (line.Length - position > MaxLineLength)
        {
            var length = MaxLineLength;
            if (char.IsHighSurrogate(line[position + length - 1]))
            {
                length--;
            }

            builder.Append(line, position, length).Append("\r\n ");
            position += length;
        }

        builder.Append(line, position, line.Length - position).Append("\r\n");
    }
}
