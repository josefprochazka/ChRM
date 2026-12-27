using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Audit;
using ChRM.Domain.Schedule;
using FluentValidation;

namespace ChRM.Application.Schedule;

public interface IScheduleColumnService
{
    Task<IReadOnlyList<ScheduleColumnDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken);

    Task<ScheduleColumnDto> CreateAsync(UpsertColumnRequest request, CancellationToken cancellationToken);

    Task<ScheduleColumnDto> UpdateAsync(Guid id, UpsertColumnRequest request, CancellationToken cancellationToken);

    Task ReorderAsync(ReorderColumnsRequest request, CancellationToken cancellationToken);

    /// <summary>Smaže sloupec včetně všech zapsaných buněk (pro zachování historie raději sloupec skryj).</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>Nastavení sloupců rozpisu (admin). Pořadí a barvy si kostel určí sám.</summary>
internal sealed class ScheduleColumnService(
    IScheduleRepository schedule,
    IServiceTypeRepository serviceTypes,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<UpsertColumnRequest> validator) : IScheduleColumnService
{
    public Task<IReadOnlyList<ScheduleColumnDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleRead);
        return schedule.ListColumnsAsync(includeInactive && currentUser.HasPermission(Permissions.ScheduleSetup), cancellationToken);
    }

    public async Task<ScheduleColumnDto> CreateAsync(UpsertColumnRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleSetup);
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await EnsureServiceTypeExistsAsync(request.ServiceTypeId, cancellationToken);
        await EnsureServiceTypeExistsAsync(request.SecondServiceTypeId, cancellationToken);

        var columns = await schedule.GetColumnsAsync(cancellationToken);
        var sortOrder = columns.Count == 0 ? 0 : columns.Max(c => c.SortOrder) + 1;
        var column = ScheduleColumn.Create(
            request.Name, request.Hint, request.Color, request.Kind, sortOrder, request.ServiceTypeId, request.AllowSelfSignup, request.SecondServiceTypeId, request.AllowOthers);
        schedule.AddColumn(column);
        Audit(column.Name);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await FindAsync(column.Id, cancellationToken);
    }

    public async Task<ScheduleColumnDto> UpdateAsync(Guid id, UpsertColumnRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleSetup);
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await EnsureServiceTypeExistsAsync(request.ServiceTypeId, cancellationToken);
        await EnsureServiceTypeExistsAsync(request.SecondServiceTypeId, cancellationToken);

        var column = await LoadAsync(id, cancellationToken);
        column.Update(
            request.Name, request.Hint, request.Color, request.Kind, request.ServiceTypeId, request.AllowSelfSignup, request.SecondServiceTypeId, request.AllowOthers);
        column.SetActive(request.IsActive);
        Audit(column.Name);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await FindAsync(id, cancellationToken);
    }

    public async Task ReorderAsync(ReorderColumnsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        currentUser.EnsurePermission(Permissions.ScheduleSetup);

        var columns = await schedule.GetColumnsAsync(cancellationToken);
        var position = 0;
        foreach (var id in request.ColumnIds.Distinct())
        {
            columns.FirstOrDefault(c => c.Id == id)?.MoveTo(position++);
        }

        // Sloupce, které v požadavku chybí (např. skryté), jdou na konec v původním pořadí.
        foreach (var column in columns.Where(c => !request.ColumnIds.Contains(c.Id)).OrderBy(c => c.SortOrder))
        {
            column.MoveTo(position++);
        }

        Audit(null);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ScheduleSetup);
        var column = await LoadAsync(id, cancellationToken);
        await schedule.RemoveColumnAsync(column, cancellationToken);
        Audit(column.Name);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private void Audit(string? details) =>
        auditLog.Add(AuditLogEntry.Create(AuditAction.ScheduleColumnsChanged, currentUser.PersonId, null, details, clock.Now));

    private async Task EnsureServiceTypeExistsAsync(Guid? serviceTypeId, CancellationToken cancellationToken)
    {
        if (serviceTypeId is { } id && await serviceTypes.GetAsync(id, cancellationToken) is null)
        {
            throw new NotFoundException(L.T("Služba", "Service"), id);
        }
    }

    private async Task<ScheduleColumn> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await schedule.GetColumnAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Sloupec", "Column"), id);

    private async Task<ScheduleColumnDto> FindAsync(Guid id, CancellationToken cancellationToken) =>
        (await schedule.ListColumnsAsync(includeInactive: true, cancellationToken)).FirstOrDefault(c => c.Id == id)
        ?? throw new NotFoundException(L.T("Sloupec", "Column"), id);
}
