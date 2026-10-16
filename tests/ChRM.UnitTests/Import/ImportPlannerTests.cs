using ChRM.Application.Abstractions;
using ChRM.Application.Import;
using ChRM.Domain.People;

namespace ChRM.UnitTests.Import;

public sealed class ImportPlannerTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 16, 10, 0, 0, TimeSpan.Zero);

    private static CsvPersonRow Row(int number, string? first, string? last, string? email = null, string? membership = null, string? firstVisit = null) =>
        new(number, first, last, email, membership, firstVisit);

    [Fact]
    public void New_person_is_created_with_parsed_values()
    {
        var plan = ImportPlanner.Plan([Row(2, "Karel", "Nový", "karel@example.com", "nečlen", "5.10.2026")], []);

        var row = Assert.Single(plan);
        Assert.Equal(ImportRowStatus.Create, row.Status);
        Assert.Equal(MembershipStatus.NonMember, row.Data!.Membership);
        Assert.Equal(new DateOnly(2026, 10, 5), row.Data.FirstVisitOn);
    }

    [Fact]
    public void Repeated_import_matches_by_email_case_insensitively_and_creates_no_duplicate()
    {
        var existing = Person.Create("Karel", "Nový", "Karel@Example.com", MembershipStatus.Member, new DateOnly(2026, 1, 1), Now);

        var plan = ImportPlanner.Plan([Row(2, "Karel", "Nový", " karel@example.com ")], [existing]);

        Assert.Equal(ImportRowStatus.Unchanged, Assert.Single(plan).Status);
    }

    [Fact]
    public void Existing_person_only_gets_missing_values_filled()
    {
        var existing = Person.Create("Karel", "Nový", "karel@example.com", MembershipStatus.Member, null, Now);

        var plan = ImportPlanner.Plan([Row(2, "Karel", "Nový", "karel@example.com", firstVisit: "2026-03-15")], [existing]);

        var row = Assert.Single(plan);
        Assert.Equal(ImportRowStatus.Update, row.Status);
        Assert.Same(existing, row.Existing);
    }

    [Fact]
    public void Same_name_without_email_is_never_merged_automatically()
    {
        var existing = Person.Create("Eva", "Nováčková", null, MembershipStatus.NonMember, null, Now);

        // Bez diakritiky a jinou velikostí písmen – pořád stejné jméno.
        var plan = ImportPlanner.Plan([Row(2, "eva", "NOVACKOVA")], [existing]);

        Assert.Equal(ImportRowStatus.PossibleDuplicate, Assert.Single(plan).Status);
    }

    [Fact]
    public void Duplicate_rows_within_the_file_are_reported()
    {
        var plan = ImportPlanner.Plan(
            [Row(2, "Jan", "Dvořák", "jan@example.com"), Row(3, "Jan", "Dvořák", "JAN@example.com"), Row(4, "Petr", "Malý"), Row(5, "Petr", "Malý")],
            []);

        Assert.Equal(
            [ImportRowStatus.Create, ImportRowStatus.DuplicateInFile, ImportRowStatus.Create, ImportRowStatus.DuplicateInFile],
            plan.Select(r => r.Status));
    }

    [Theory]
    [InlineData(null, "Nový", null, null)]
    [InlineData("Karel", "Nový", "neni-email", null)]
    [InlineData("Karel", "Nový", null, "31.2.2026")]
    public void Invalid_rows_are_skipped_with_a_reason(string? first, string? last, string? email, string? firstVisit)
    {
        var row = Assert.Single(ImportPlanner.Plan([Row(2, first, last, email, firstVisit: firstVisit)], []));

        Assert.Equal(ImportRowStatus.Invalid, row.Status);
        Assert.False(string.IsNullOrEmpty(row.Message));
    }
}
