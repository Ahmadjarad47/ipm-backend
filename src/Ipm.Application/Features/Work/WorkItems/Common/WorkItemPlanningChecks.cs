using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>
/// Spec 14: the checks of the planning values that need the database or the caller, shared by create and the planning endpoint. Only what
/// changes is checked, so an accountable who has left the project or a version that is closed since stays until it is changed.
/// </summary>
internal static class WorkItemPlanningChecks
{
    public static async Task<Result> EnsureAsync(
        IApplicationDbContext db, ISecurityEventLog securityLog, UserAccess caller, Project project, WorkItem? item, WorkItemPlanning wanted,
        CancellationToken cancellationToken)
    {
        var accountableChanged = wanted.AccountableId != item?.AccountableId;
        var othersChanged = wanted.VersionId != item?.VersionId
            || wanted.EstimateHours != item?.EstimateHours
            || wanted.RemainingHours != item?.RemainingHours
            || (wanted.ProgressPercent != item?.ProgressPercent && wanted.ProgressPercent is not null);

        // R10: the accountable is like the assignees (tasks.assign); the rest is editing (tasks.edit). At creation tasks.create covers the rest.
        if (accountableChanged)
        {
            var assign = await WorkItemGuard.RequireAsync(caller, project.Id, Permissions.TasksAssign, securityLog, cancellationToken);
            if (assign.IsFailure)
            {
                return assign.Error;
            }
        }

        if (item is not null && othersChanged)
        {
            var edit = await WorkItemGuard.RequireAsync(caller, project.Id, Permissions.TasksEdit, securityLog, cancellationToken);
            if (edit.IsFailure)
            {
                return edit.Error;
            }
        }

        if (accountableChanged && wanted.AccountableId is { } accountableId)
        {
            var member = project.Members.Any(m => m.UserId == accountableId)
                && await db.Users.AsNoTracking().AnyAsync(u => u.Id == accountableId && u.IsActive, cancellationToken);
            if (!member)
            {
                return WorkItemErrors.AccountableInvalid; // R10
            }
        }

        if (wanted.VersionId is { } versionId && versionId != item?.VersionId)
        {
            var version = await db.ProjectVersions.AsNoTracking().SingleOrDefaultAsync(v => v.Id == versionId, cancellationToken);
            if (version is null || version.ProjectId != project.Id)
            {
                return WorkItemErrors.VersionInvalid; // R17
            }

            if (!version.TakesNewItems)
            {
                return WorkItemErrors.VersionNotOpen; // R17
            }
        }

        // R14: with progress following the status, a typed value is refused unless it is the one the item already has.
        if (wanted.ProgressPercent is { } progress && progress != item?.ProgressPercent && await WorkItemProgress.FollowsStatusAsync(db, cancellationToken))
        {
            return WorkItemErrors.ProgressIsStatusBased;
        }

        return Result.Success();
    }
}
