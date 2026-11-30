using Ipm.Domain.Common;

namespace Ipm.Application.Abstractions.Data;

/// <summary>
/// Spec 12 R3 and R4 across concurrent requests: an inactive department never holds an active user. Everything that adds an active user to a
/// department (create, transfer, activate) holds its row shared, and changing the department (rename, activate, deactivate) excludes those
/// and other changes, so the check made inside the work is still true when it is saved. A change takes the row before it writes anything, and
/// does not block saves that merely reference the department (foreign key checks), which may hold the audit chain lock meanwhile.
/// <para>
/// The work runs in one transaction, committed only when it succeeds. It may run again after a transient database failure (with an empty
/// change tracker), so it loads everything it changes by itself. Domain events would be dispatched before the commit: the work must not raise any.
/// </para>
/// </summary>
public interface IDepartmentLocks
{
    /// <summary>For work that adds an active user to the department: several may run together.</summary>
    Task<Result<T>> ForMembershipAsync<T>(Guid departmentId, Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    /// <summary>For work that changes the department itself: no membership work and no other change runs on it meanwhile.</summary>
    Task<Result<T>> ForChangeAsync<T>(Guid departmentId, Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);
}
