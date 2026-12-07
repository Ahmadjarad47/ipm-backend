using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Organization;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Common;

/// <summary>Spec 13 §3: who may upload to a department, and who may delete a file. A refusal is a 403 and is logged.</summary>
internal static class DepartmentStructureAccess
{
    /// <summary><c>structure.manage</c> uploads to any department they can view; <c>structure.upload</c> only to the caller's current department.</summary>
    public static async Task<Result<UserAccess>> RequireUploadAsync(
        IApplicationDbContext db, IUserContext user, IAccessService access, ISecurityEventLog securityLog, Guid departmentId, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(user, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var own = await DepartmentAccess.CallerDepartmentIdAsync(db, caller.Value, cancellationToken);
        var allowed = (caller.Value.Has(Permissions.StructureManage) && DepartmentAccess.CanView(caller.Value, departmentId, own))
            || (caller.Value.Has(Permissions.StructureUpload) && own == departmentId);
        return allowed ? caller.Value : await DenyAsync(caller.Value, securityLog, Permissions.StructureUpload, cancellationToken);
    }

    /// <summary>R11: <c>structure.manage</c> deletes any file; the uploader deletes their own with <c>structure.upload</c> while still in the department.</summary>
    public static async Task<Result<UserAccess>> RequireDeleteAsync(
        IApplicationDbContext db, IUserContext user, IAccessService access, ISecurityEventLog securityLog, DepartmentFile file, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(user, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        if (caller.Value.Has(Permissions.StructureManage))
        {
            return caller.Value;
        }

        if (file.UploadedBy == caller.Value.UserId && caller.Value.Has(Permissions.StructureUpload)
            && await DepartmentAccess.CallerDepartmentIdAsync(db, caller.Value, cancellationToken) == file.DepartmentId)
        {
            return caller.Value;
        }

        return await DenyAsync(caller.Value, securityLog, Permissions.StructureManage, cancellationToken);
    }

    private static async Task<Error> DenyAsync(UserAccess caller, ISecurityEventLog securityLog, string permission, CancellationToken cancellationToken)
    {
        await securityLog.LogAsync(SecurityEventType.PermissionDenied, caller.UserId, null, permission: permission, cancellationToken: cancellationToken);
        return AuthErrors.Forbidden;
    }
}
