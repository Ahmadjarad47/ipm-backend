using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Features.Identity.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>
/// Spec 12 R14, who may look into a department: every one with <c>departments.view_all</c>, and with <c>departments.view</c> only the one
/// the caller belongs to now. Department names are public (the lookup), so a refusal is a 403 and is logged.
/// </summary>
internal static class DepartmentAccess
{
    public static Task<Guid?> CallerDepartmentIdAsync(IApplicationDbContext db, UserAccess caller, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().Where(u => u.Id == caller.UserId).Select(u => (Guid?)u.DepartmentId).SingleOrDefaultAsync(cancellationToken);

    public static bool CanView(UserAccess caller, Guid departmentId, Guid? ownDepartmentId) =>
        caller.Has(Permissions.DepartmentsViewAll) || (caller.Has(Permissions.DepartmentsView) && ownDepartmentId == departmentId);

    /// <summary>
    /// The caller when they may view the department. <paramref name="managersToo"/> also lets <c>departments.manage</c> in (reading the
    /// department itself, not its members or its work).
    /// </summary>
    public static async Task<Result<UserAccess>> RequireViewAsync(
        IApplicationDbContext db, IUserContext user, IAccessService access, ISecurityEventLog securityLog, Guid departmentId,
        CancellationToken cancellationToken, bool managersToo = false)
    {
        var caller = await AccessChecks.CallerAsync(user, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        if (managersToo && caller.Value.Has(Permissions.DepartmentsManage))
        {
            return caller.Value;
        }

        var own = await CallerDepartmentIdAsync(db, caller.Value, cancellationToken);
        if (CanView(caller.Value, departmentId, own))
        {
            return caller.Value;
        }

        return await DenyAsync(caller.Value, securityLog, cancellationToken);
    }

    /// <summary>The refusal of a caller who may not view what they asked for, written to the security events.</summary>
    public static async Task<Error> DenyAsync(UserAccess caller, ISecurityEventLog securityLog, CancellationToken cancellationToken)
    {
        await securityLog.LogAsync(
            SecurityEventType.PermissionDenied, caller.UserId, null, permission: Permissions.DepartmentsViewAll, cancellationToken: cancellationToken);
        return AuthErrors.Forbidden;
    }
}
