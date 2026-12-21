using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Features.Identity.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.ProjectFields.Common;

/// <summary>Spec 16 R11: the role a user field gives is a project role, and the caller holds every permission of it.</summary>
internal static class ProjectFieldRoleCheck
{
    public static async Task<Result> EnsureAsync(
        IApplicationDbContext db, IUserContext user, IAccessService access, Guid? roleId, CancellationToken cancellationToken)
    {
        if (roleId is not { } id)
        {
            return Result.Success();
        }

        var caller = await AccessChecks.CallerAsync(user, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (role is null || role.Scope != RoleScope.Project)
        {
            return ProjectFieldErrors.GrantsRoleInvalid("الدور المختار غير موجود أو ليس دور مشروع.");
        }

        return AccessChecks.EnsureGrantable(caller.Value, role.EffectivePermissions).IsFailure
            ? ProjectFieldErrors.GrantsRoleInvalid($"لا تملك كل صلاحيات الدور «{role.Name}» لتعطيه من حقل.")
            : Result.Success();
    }
}
