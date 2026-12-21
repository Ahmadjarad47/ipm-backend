using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Projects.Commands.SetProjectDepartments;

internal sealed class SetProjectDepartmentsCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<SetProjectDepartmentsCommand, ProjectResponse>
{
    public async ValueTask<Result<ProjectResponse>> Handle(SetProjectDepartmentsCommand command, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ChangeAsync(db, currentUser, access, securityLog, command.Id, Permissions.ProjectsMembersManage, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (project, caller) = (guarded.Value.Project, guarded.Value.Caller);
        if (!project.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var editable = project.EnsureEditable(); // part 04 R6
        if (editable.IsFailure)
        {
            return editable.Error;
        }

        // R9: active departments, project roles, and only roles the caller could hand out themselves (part 04 R8).
        var departmentIds = command.Departments.Select(d => d.DepartmentId).Distinct().ToList();
        var activeDepartments = await db.Departments.AsNoTracking().CountAsync(d => departmentIds.Contains(d.Id) && d.IsActive, cancellationToken);
        if (activeDepartments != departmentIds.Count)
        {
            return ProjectErrors.DepartmentsInvalid("أحد الأقسام غير موجود أو غير نشط.");
        }

        var before = project.Departments.Select(d => d.RoleId);
        var roleIds = command.Departments.Select(d => d.RoleId).Concat(before).Distinct().ToList();
        var roles = await db.Roles.AsNoTracking().Where(r => roleIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, cancellationToken);
        if (command.Departments.Any(d => !roles.TryGetValue(d.RoleId, out var role) || role.Scope != RoleScope.Project))
        {
            return ProjectErrors.DepartmentsInvalid("دور القسم يجب أن يكون دوراً على مستوى المشروع.");
        }

        foreach (var role in roles.Values)
        {
            var grantable = ProjectGuard.EnsureGrantableIn(caller, project.Id, role.EffectivePermissions);
            if (grantable.IsFailure)
            {
                return grantable.Error;
            }
        }

        var set = project.SetDepartments([.. command.Departments.Select(d => (d.DepartmentId, d.RoleId))]);
        if (set.IsFailure)
        {
            return set.Error;
        }

        var touched = await DepartmentMembers.SyncProjectAsync(db, project, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        foreach (var userId in touched)
        {
            await access.InvalidateAsync(userId, cancellationToken);
        }

        return project.ToResponse();
    }
}
