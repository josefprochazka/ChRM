using System.Globalization;
using System.Text.RegularExpressions;
using ChRM.Application.Schedule;
using ChRM.Domain.Elders;
using ChRM.Domain.People;

namespace ChRM.Application.Elders;

/// <summary>
/// Sheet „Staršovstvo – Agenda setkání“: 1. list agenda, 2. lidé, 3. úkoly. Další listy se nečtou.
/// Jen rozebere tabulku na texty; přiřazení lidí a ukládání dělá <see cref="ElderImportService"/>.
/// </summary>
internal static partial class ElderSheetParser
{
    public const int SheetCount = 3;

    internal sealed record Item(string? Topic, string? Who, string? Comment, int? Minutes, bool Done, string? Decision);

    internal sealed record Meeting(DateOnly Date, int StartMinutes, List<Item> Items);

    internal sealed record Case(ElderCaseKind Kind, string Name, string? Responsible, string? Step1, string? Step2, string? Step3, string? Note);

    internal sealed record TaskRow(DateOnly Date, string? Who, string Text, string? Note, bool Done);

    internal sealed record Sheet(List<Meeting> Meetings, List<string> Topics, List<Case> Cases, List<TaskRow> Tasks, List<string> Warnings);

    public static Sheet Parse(IReadOnlyList<IReadOnlyList<string[]>> sheets, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        if (sheets.Count < SheetCount
            || Cell(sheets[0], 0, 1) != "Téma" || Cell(sheets[1], 0, 0) != "Otazníky" || Cell(sheets[2], 0, 3) != "Úkol")
        {
            throw new DomainException(L.T(
                "Tohle nevypadá jako sheet staršovstva. První tři listy mají být Agenda, LIDI a Úkoly.",
                "This does not look like the elders’ sheet. The first three tabs should be the agenda, people and tasks."));
        }

        var warnings = new List<string>();
        var (meetings, topics) = ParseAgenda(sheets[0], warnings);
        return new Sheet(meetings, topics, ParseCases(sheets[1]), ParseTasks(sheets[2], today), warnings);
    }

    /// <summary>Datum agendy: z buňky s datem, „16.12.2025“ i „28/10/2025“. Nesmysl („05/xx/2024“) → null.</summary>
    internal static DateOnly? ParseDate(string value) =>
        DateOnly.TryParseExact(value, ["yyyy-MM-dd", "d.M.yyyy", "d. M. yyyy", "d/M/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        && date.Year is >= 2000 and <= 2100
            ? date
            : null;

    private static (List<Meeting> Meetings, List<string> Topics) ParseAgenda(IReadOnlyList<string[]> rows, List<string> warnings)
    {
        var meetings = new Dictionary<DateOnly, Meeting>();
        var topics = new List<string>();
        var badDates = new Dictionary<string, int>();
        DateOnly? current = null;
        foreach (var row in rows.Skip(1))
        {
            // Témata na příště jsou vpravo ve sloupci K; nadpis období („2025-2028“) ani zatoulané kusy starých tabulek k nim nepatří.
            if (Get(row, 10) is { } topic && Get(row, 9) is null && Get(row, 11) is null && !Period().IsMatch(topic))
            {
                topics.Add(topic);
            }

            var item = new Item(Get(row, 1), Get(row, 2), Get(row, 3), Minutes(Get(row, 4)), Get(row, 6) == "1", Get(row, 7));
            var dateText = Get(row, 0);
            var date = dateText is null ? current : ParseDate(dateText);
            if (dateText is null && item.Topic is null && item.Who is null)
            {
                continue; // oddělovač mezi setkáními
            }

            if (item.Topic is null && item.Who is null && item.Comment is null && item.Decision is null)
            {
                current = date ?? current;
                continue;
            }

            current = date;
            if (date is not { } day)
            {
                badDates[dateText ?? "–"] = badDates.GetValueOrDefault(dateText ?? "–") + 1;
                continue;
            }

            if (!meetings.TryGetValue(day, out var meeting))
            {
                meetings[day] = meeting = new Meeting(day, StartOf(Get(row, 5)), []);
            }

            meeting.Items.Add(item);
        }

        warnings.AddRange(badDates.Select(b => L.T(
            $"Agenda: „{b.Key}“ není datum, tyhle řádky se nepřenesou (počet: {b.Value}).",
            $"Agenda: “{b.Key}” is not a date, these rows will not be moved (count: {b.Value}).")));
        return ([.. meetings.Values.OrderBy(m => m.Date)], topics);
    }

    private static List<Case> ParseCases(IReadOnlyList<string[]> rows)
    {
        var cases = new List<Case>();
        foreach (var row in rows.Skip(1))
        {
            if (Get(row, 0) is { } question)
            {
                cases.Add(new Case(ElderCaseKind.Question, question, null, Get(row, 1), Get(row, 2), Get(row, 3), null));
            }

            if (Get(row, 5) is { } newcomer)
            {
                cases.Add(new Case(ElderCaseKind.Newcomer, newcomer, Get(row, 6), null, null, null, Get(row, 7)));
            }

            if (Get(row, 10) is { } lost)
            {
                cases.Add(new Case(ElderCaseKind.Lost, lost, null, null, null, null, null));
            }
        }

        return cases;
    }

    /// <summary>Datum platí i pro další řádky pod ním. Řádek jen s textem nebo poznámkou pokračuje v předchozím úkolu.</summary>
    private static List<TaskRow> ParseTasks(IReadOnlyList<string[]> rows, DateOnly today)
    {
        var tasks = new List<TaskRow>();
        DateOnly? current = null;
        foreach (var row in rows.Skip(1))
        {
            var (who, text, note) = (Get(row, 1), Get(row, 3), Get(row, 4));
            var date = Get(row, 0) is { } value ? ParseDate(value) : null;
            current = date ?? current;
            if (text is null && note is null)
            {
                continue;
            }

            if (date is null && who is null && tasks.Count > 0)
            {
                var last = tasks[^1];
                tasks[^1] = last with { Text = Join(last.Text, text)!, Note = Join(last.Note, note) };
            }
            else if (text is not null)
            {
                tasks.Add(new TaskRow(current ?? today, who, text, note, Get(row, 2) == "1"));
            }
        }

        return tasks;
    }

    private static string? Join(string? first, string? second)
    {
        if (first is null)
        {
            return second;
        }

        return second is null ? first : $"{first}\n{second}";
    }

    /// <summary>Čas je zlomek dne (0,8333 = 20:00). Starší setkání mají večer zapsaný jako dopoledne (7:00 místo 19:00).</summary>
    private static int StartOf(string? value)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var fraction) || fraction is <= 0 or >= 1)
        {
            return ElderMeeting.DefaultStart;
        }

        var minutes = (int)Math.Round(fraction * 24 * 60);
        return minutes < 12 * 60 ? minutes + (12 * 60) : Math.Min(minutes, (24 * 60) - 1);
    }

    private static int? Minutes(string? value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var minutes) && minutes is >= 1 and <= ElderAgendaItem.MaxMinutes
            ? (int)minutes
            : null;

    private static string? Cell(IReadOnlyList<string[]> rows, int row, int column) => row < rows.Count ? Get(rows[row], column) : null;

    private static string? Get(string[] row, int index)
    {
        var value = index < row.Length ? row[index].Trim() : string.Empty;
        return value.Length == 0 ? null : WholeNumber().Replace(value, "$1");
    }

    [GeneratedRegex(@"^\d{4}\s*[-–]\s*\d{4}$")]
    private static partial Regex Period();

    // Google Sheets ukládá i celá čísla jako „30000.0“.
    [GeneratedRegex(@"^(\d+)\.0$")]
    private static partial Regex WholeNumber();
}

/// <summary>„Jan, Petr“ ze sheetu → lidé v appce. Komu nejde přiřadit člověka, zůstane jako text.</summary>
internal sealed class ElderNameResolver
{
    private readonly Dictionary<string, Guid> _aliases = new(StringComparer.Ordinal);
    private readonly PersonNameMatcher _elders;
    private readonly PersonNameMatcher _everyone;
    private readonly Dictionary<string, int> _unknown = new(StringComparer.CurrentCultureIgnoreCase);

    public ElderNameResolver(IReadOnlyList<Person> people, HashSet<Guid> elderIds, IReadOnlyDictionary<string, Guid> aliases)
    {
        foreach (var (name, id) in aliases)
        {
            _aliases[ScheduleSheetParser.Normalize(name)] = id;
        }

        _elders = Matcher(people.Where(p => elderIds.Contains(p.Id)));
        _everyone = Matcher(people);
    }

    /// <summary>Od nejčastějšího.</summary>
    public IReadOnlyList<string> Unknown =>
        [.. _unknown.OrderByDescending(n => n.Value).ThenBy(n => n.Key, StringComparer.CurrentCulture).Select(n => n.Key)];

    /// <summary>Kdo něco dělá – přednost mají starší („Petr“ v úkolech je starší Petr).</summary>
    public ElderWho Who(string? raw)
    {
        if (raw is null)
        {
            return ElderWho.Nobody;
        }

        if (ScheduleSheetParser.Normalize(raw) is "vsichni" or "all")
        {
            return ElderWho.All;
        }

        var ids = new List<Guid>();
        var rest = new List<string>();
        foreach (var name in Split(raw))
        {
            if (Find(name) is { } id)
            {
                ids.Add(id);
            }
            else
            {
                rest.Add(name);
                _unknown[name] = _unknown.GetValueOrDefault(name) + 1;
            }
        }

        return new ElderWho(false, [.. ids.Distinct()], rest.Count == 0 ? null : Clip(string.Join(", ", rest)));
    }

    /// <summary>O kom je řeč. Jen křestní jméno se nepřiřazuje – mohl by to být někdo úplně jiný.</summary>
    public ElderWho Subject(string raw)
    {
        var ids = Split(raw).Select(name => name.Contains(' ', StringComparison.Ordinal) ? _everyone.Match(name) : null).ToList();
        return ids.Count > 0 && ids.TrueForAll(id => id is not null)
            ? new ElderWho(false, [.. ids.Select(id => id!.Value).Distinct()], null)
            : new ElderWho(false, [], Clip(raw));
    }

    private Guid? Find(string name) =>
        _aliases.TryGetValue(ScheduleSheetParser.Normalize(name), out var id) ? id : _elders.Match(name) ?? _everyone.Match(name);

    private static string[] Split(string raw) =>
        raw.Split([',', '&', '+', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string Clip(string text) => text.Length > ElderWho.TextMaxLength ? text[..ElderWho.TextMaxLength] : text;

    private static PersonNameMatcher Matcher(IEnumerable<Person> source)
    {
        var people = source.Where(p => !p.IsArchived).ToList();
        var matcher = new PersonNameMatcher(people.Select(p => (p.Id, p.FirstName, p.LastName)));
        foreach (var person in people)
        {
            foreach (var nickname in person.Nicknames)
            {
                matcher.AddNickname(person.Id, nickname);
            }
        }

        return matcher;
    }
}
