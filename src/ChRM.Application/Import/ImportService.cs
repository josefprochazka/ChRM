using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Audit;
using ChRM.Domain.People;

namespace ChRM.Application.Import;

public sealed record ImportRowResultDto(int RowNumber, ImportRowStatus Status, string? Name, string? Message);

public sealed record ImportResultDto(
    bool Committed,
    int Created,
    int Updated,
    int Unchanged,
    int Skipped,
    IReadOnlyList<ImportRowResultDto> Rows);

public interface IImportService
{
    /// <summary>Náhled – nic neuloží, jen řekne, co by se stalo.</summary>
    Task<ImportResultDto> PreviewAsync(Stream csv, CancellationToken cancellationToken);

    Task<ImportResultDto> ImportAsync(Stream csv, CancellationToken cancellationToken);
}

/// <summary>Opakovaný import lidí z CSV (export z Google Sheets) bez vytváření duplicit.</summary>
internal sealed class ImportService(
    IPeopleCsvReader csvReader,
    IPersonRepository people,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock) : IImportService
{
    public Task<ImportResultDto> PreviewAsync(Stream csv, CancellationToken cancellationToken) =>
        RunAsync(csv, commit: false, cancellationToken);

    public Task<ImportResultDto> ImportAsync(Stream csv, CancellationToken cancellationToken) =>
        RunAsync(csv, commit: true, cancellationToken);

    private async Task<ImportResultDto> RunAsync(Stream csv, bool commit, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.PeopleImport);

        var rows = await csvReader.ReadAsync(csv, cancellationToken);
        var existing = await people.ListAllAsync(cancellationToken);
        var plan = ImportPlanner.Plan(rows, existing);

        if (commit)
        {
            foreach (var row in plan)
            {
                Apply(row);
            }

            var created = plan.Count(r => r.Status == ImportRowStatus.Create);
            var updated = plan.Count(r => r.Status == ImportRowStatus.Update);
            auditLog.Add(AuditLogEntry.Create(
                AuditAction.PeopleImported, currentUser.PersonId, null, $"created={created}; updated={updated}", clock.Now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new ImportResultDto(
            commit,
            plan.Count(r => r.Status == ImportRowStatus.Create),
            plan.Count(r => r.Status == ImportRowStatus.Update),
            plan.Count(r => r.Status == ImportRowStatus.Unchanged),
            plan.Count(r => r.Status is ImportRowStatus.Invalid or ImportRowStatus.PossibleDuplicate or ImportRowStatus.DuplicateInFile),
            [.. plan.Select(r => new ImportRowResultDto(
                r.RowNumber, r.Status, r.Data is null ? null : $"{r.Data.FirstName} {r.Data.LastName}", r.Message))]);
    }

    private void Apply(PlannedRow row)
    {
        switch (row.Status)
        {
            case ImportRowStatus.Create:
                var data = row.Data!;
                people.Add(Person.Create(
                    data.FirstName, data.LastName, data.Email, data.Membership ?? MembershipStatus.NonMember, data.FirstVisitOn, clock.Now));
                break;
            case ImportRowStatus.Update:
                row.Existing!.FillMissing(row.Data!.Email, row.Data.FirstVisitOn, clock.Now);
                break;
            default:
                break;
        }
    }
}
