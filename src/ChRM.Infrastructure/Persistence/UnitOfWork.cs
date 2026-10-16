using ChRM.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence;

internal sealed class UnitOfWork(ChrmDbContext db) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    // Ukázka: execution strategy + transakce – s EnableRetryOnFailure (Azure SQL) se musí
    // ruční transakce spouštět uvnitř strategie, aby se při výpadku spojení zopakovala celá.
    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return operation(cancellationToken);
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await operation(ct);
            await transaction.CommitAsync(ct);
        }, cancellationToken);
    }
}
