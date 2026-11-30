using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Infrastructure.Persistence;

/// <summary>
/// A row lock on <c>org.departments</c> (<c>FOR SHARE</c> or <c>FOR NO KEY UPDATE</c>) held until the transaction ends. Under read committed,
/// the statements after the lock see what the request that held it before has committed. A department that does not exist locks nothing; the
/// work reports it itself.
/// <para>
/// A change must not take <c>FOR UPDATE</c>: that also blocks the <c>FOR KEY SHARE</c> of foreign key checks, which a save makes (an
/// assignment row, say) while it holds the audit chain lock the change needs next, a deadlock. A rename to another normalized name still
/// raises the lock to <c>FOR UPDATE</c> at its UPDATE (a uniquely indexed column). That is after its audit row, so it then holds the audit
/// chain lock: safe as long as every save writes its audit rows before the rows that reference a department (EF orders independent commands
/// by table name, <c>audit_log</c> first).
/// </para>
/// </summary>
internal sealed class DepartmentLocks(ApplicationDbContext db) : IDepartmentLocks
{
    private static readonly string Shared = $"SELECT 1 FROM {Schemas.Organization}.departments WHERE id = {{0}} FOR SHARE";

    private static readonly string Change = $"SELECT 1 FROM {Schemas.Organization}.departments WHERE id = {{0}} FOR NO KEY UPDATE";

    public Task<Result<T>> ForMembershipAsync<T>(Guid departmentId, Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken) =>
        RunAsync(Shared, departmentId, work, cancellationToken);

    public Task<Result<T>> ForChangeAsync<T>(Guid departmentId, Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken) =>
        RunAsync(Change, departmentId, work, cancellationToken);

    private Task<Result<T>> RunAsync<T>(string sql, Guid departmentId, Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
    {
        var attempts = 0;

        // The retrying execution strategy only allows a transaction opened inside it.
        return db.Database.CreateExecutionStrategy().ExecuteAsync(
            async token =>
            {
                if (attempts++ > 0)
                {
                    db.ChangeTracker.Clear(); // what the failed attempt tracked was rolled back
                }

                await using var transaction = await db.Database.BeginTransactionAsync(token);
                await db.Database.ExecuteSqlRawAsync(sql, [departmentId], token);
                var result = await work(token);
                if (result.IsSuccess)
                {
                    await transaction.CommitAsync(token);
                }

                return result;
            },
            cancellationToken);
    }
}
