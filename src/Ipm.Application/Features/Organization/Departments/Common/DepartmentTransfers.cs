using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>
/// Spec 12 R4 and R5: the one way a user enters a department, with the membership history. Call it inside
/// <see cref="IDepartmentLocks.ForMembershipAsync"/> for the target department, so it cannot be deactivated before the save.
/// Nothing is saved here.
/// </summary>
internal static class DepartmentTransfers
{
    /// <summary>A new user: checks their department and opens their first period.</summary>
    public static async Task<Result> StartAsync(
        IApplicationDbContext db, User user, Guid? by, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var accepts = await EnsureAcceptsAsync(db, user.DepartmentId, cancellationToken);
        if (accepts.IsFailure)
        {
            return accepts;
        }

        db.DepartmentMemberships.Add(DepartmentMembership.Start(user.Id, user.DepartmentId, at, by));
        return Result.Success();
    }

    /// <summary>
    /// Moves the user: closes the open period (a user may have none) and opens one in the target. Their open work stays assigned as it is.
    /// Moving to the department they are already in does nothing.
    /// </summary>
    public static async Task<Result> MoveAsync(
        IApplicationDbContext db, User user, Guid departmentId, Guid? by, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (user.DepartmentId == departmentId)
        {
            return Result.Success();
        }

        var accepts = await EnsureAcceptsAsync(db, departmentId, cancellationToken);
        if (accepts.IsFailure)
        {
            return accepts;
        }

        var open = await db.DepartmentMemberships.SingleOrDefaultAsync(m => m.UserId == user.Id && m.ToAt == null, cancellationToken);
        open?.End(at);
        user.MoveToDepartment(departmentId);
        db.DepartmentMemberships.Add(DepartmentMembership.Start(user.Id, departmentId, at, by));
        return Result.Success();
    }

    private static async Task<Result> EnsureAcceptsAsync(IApplicationDbContext db, Guid departmentId, CancellationToken cancellationToken)
    {
        var active = await db.Departments.AsNoTracking()
            .Where(d => d.Id == departmentId)
            .Select(d => (bool?)d.IsActive)
            .SingleOrDefaultAsync(cancellationToken);
        return active switch
        {
            null => DepartmentErrors.NotFound,
            false => DepartmentErrors.Inactive,
            _ => Result.Success(),
        };
    }
}
