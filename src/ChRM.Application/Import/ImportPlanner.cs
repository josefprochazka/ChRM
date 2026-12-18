using System.Globalization;
using System.Net.Mail;
using System.Text;
using ChRM.Application.Abstractions;
using ChRM.Domain.People;

namespace ChRM.Application.Import;

public enum ImportRowStatus
{
    Create,
    Update,
    Unchanged,
    PossibleDuplicate,
    DuplicateInFile,
    Invalid,
}

public sealed record ParsedPerson(string FirstName, string LastName, string? Email, MembershipStatus? Membership, DateOnly? FirstVisitOn);

public sealed record PlannedRow(int RowNumber, ImportRowStatus Status, string? Message, ParsedPerson? Data, Person? Existing);

/// <summary>
/// Rozhodne, co se s každým řádkem CSV stane. Čistá funkce bez databáze → snadno testovatelná.
/// Pravidla: párování podle e-mailu; bez e-mailu podle jména bez diakritiky, ale jen jako
/// „možná duplicita“ (nikdy automaticky nesloučit); existující záznamy se jen doplní.
/// </summary>
public static class ImportPlanner
{
    private static readonly string[] DateFormats = ["d.M.yyyy", "d. M. yyyy", "yyyy-MM-dd", "d/M/yyyy", "M/d/yyyy"];

    private static readonly HashSet<string> MemberValues = new(StringComparer.OrdinalIgnoreCase) { "clen", "member", "ano", "yes", "1", "true", "x" };
    private static readonly HashSet<string> NonMemberValues = new(StringComparer.OrdinalIgnoreCase) { "neclen", "nonmember", "non-member", "ne", "no", "0", "false" };

    public static IReadOnlyList<PlannedRow> Plan(IReadOnlyList<CsvPersonRow> rows, IReadOnlyList<Person> existingPeople)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(existingPeople);

        var byEmail = existingPeople
            .Where(p => p.NormalizedEmail is not null)
            .ToDictionary(p => p.NormalizedEmail!, StringComparer.Ordinal);
        var byName = existingPeople.ToLookup(p => NameKey(p.FirstName, p.LastName), StringComparer.Ordinal);

        var seenEmails = new HashSet<string>(StringComparer.Ordinal);
        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<PlannedRow>(rows.Count);

        foreach (var row in rows)
        {
            if (!TryParse(row, out var data, out var error))
            {
                result.Add(new PlannedRow(row.RowNumber, ImportRowStatus.Invalid, error, null, null));
                continue;
            }

            var nameKey = NameKey(data.FirstName, data.LastName);
            var email = Person.NormalizeEmail(data.Email);
            var duplicateInFile = email is not null ? !seenEmails.Add(email) : !seenNames.Add(nameKey);
            if (email is not null)
            {
                seenNames.Add(nameKey);
            }

            if (duplicateInFile)
            {
                result.Add(new PlannedRow(row.RowNumber, ImportRowStatus.DuplicateInFile, L.T("Stejný člověk je v souboru vícekrát.", "The same person appears in the file more than once."), data, null));
                continue;
            }

            if (email is not null && byEmail.TryGetValue(email, out var existing))
            {
                var fillsSomething = existing.FirstVisitOn is null && data.FirstVisitOn is not null;
                result.Add(new PlannedRow(
                    row.RowNumber,
                    fillsSomething ? ImportRowStatus.Update : ImportRowStatus.Unchanged,
                    fillsSomething ? L.T("Doplní se datum prvního příchodu.", "The first visit date will be filled in.") : null,
                    data,
                    existing));
                continue;
            }

            if (byName[nameKey].Any(p => email is null || p.NormalizedEmail is null))
            {
                result.Add(new PlannedRow(
                    row.RowNumber,
                    ImportRowStatus.PossibleDuplicate,
                    L.T("Člověk se stejným jménem už existuje – přeskočeno, zkontrolujte ručně.", "A person with the same name already exists – skipped, please check manually."),
                    data,
                    null));
                continue;
            }

            result.Add(new PlannedRow(row.RowNumber, ImportRowStatus.Create, null, data, null));
        }

        return result;
    }

    /// <summary>Klíč jména pro hledání duplicit: bez diakritiky, malými písmeny, bez nadbytečných mezer.</summary>
    public static string NameKey(string firstName, string lastName) =>
        $"{Simplify(firstName)}|{Simplify(lastName)}";

    private static bool TryParse(CsvPersonRow row, out ParsedPerson data, out string? error)
    {
        data = null!;
        var firstName = row.FirstName?.Trim();
        var lastName = row.LastName?.Trim();
        var email = string.IsNullOrWhiteSpace(row.Email) ? null : row.Email.Trim();

        if (string.IsNullOrEmpty(firstName) || string.IsNullOrEmpty(lastName))
        {
            error = L.T("Chybí jméno.", "The first name is missing.");
            return false;
        }

        if (firstName.Length > Person.NameMaxLength || lastName.Length > Person.NameMaxLength)
        {
            error = L.T("Jméno nebo příjmení je příliš dlouhé.", "The first or last name is too long.");
            return false;
        }

        if (email is not null && (email.Length > Person.EmailMaxLength || !MailAddress.TryCreate(email, out _)))
        {
            error = L.T("Neplatný e-mail.", "Invalid e-mail.");
            return false;
        }

        MembershipStatus? membership = null;
        if (!string.IsNullOrWhiteSpace(row.Membership))
        {
            var value = Simplify(row.Membership);
            membership = MemberValues.Contains(value) ? MembershipStatus.Member
                : NonMemberValues.Contains(value) ? MembershipStatus.NonMember
                : null;
            if (membership is null)
            {
                error = L.T("Neznámá hodnota členství (použijte člen / nečlen).", "Unknown membership value (use member / non-member).");
                return false;
            }
        }

        DateOnly? firstVisit = null;
        if (!string.IsNullOrWhiteSpace(row.FirstVisit))
        {
            if (!DateOnly.TryParseExact(row.FirstVisit.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                error = L.T("Neplatné datum prvního příchodu (použijte např. 15.3.2025).", "Invalid first visit date (use e.g. 2025-03-15).");
                return false;
            }

            firstVisit = parsed;
        }

        data = new ParsedPerson(firstName, lastName, email, membership, firstVisit);
        error = null;
        return true;
    }

    private static string Simplify(string value)
    {
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.IsWhiteSpace(c) ? ' ' : char.ToLowerInvariant(c));
            }
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
