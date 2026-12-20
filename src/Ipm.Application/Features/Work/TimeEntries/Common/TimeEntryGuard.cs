using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.TimeEntries.Common;

/// <summary>R1, R3: who may write which entry, and the activity check.</summary>
internal static class TimeEntryGuard
{
    /// <summary>R1/R3: your own entry with time.log, anyone's with time.manage. The person must be a member of the project.</summary>
    public static async Task<Result> EnsureMayWriteAsync(
        UserAccess caller, Project project, Guid userId, ISecurityEventLog securityLog, CancellationToken cancellationToken)
    {
        var permission = userId == caller.UserId && !caller.Can(Permissions.TimeManage, project.Id) ? Permissions.TimeLog : Permissions.TimeManage;
        var allowed = await WorkItemGuard.RequireAsync(caller, project.Id, permission, securityLog, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        return userId == caller.UserId || project.Members.Any(m => m.UserId == userId)
            ? Result.Success()
            : TimeErrors.EntryInvalid("الوقت يُسجَّل لعضو في المشروع.");
    }

    /// <summary>R1: an activity that exists and is switched on (or none).</summary>
    public static async Task<Result> EnsureActivityAsync(IApplicationDbContext db, Guid? activityId, Guid? current, CancellationToken cancellationToken)
    {
        if (activityId is not { } id || id == current)
        {
            return Result.Success();
        }

        return await db.TimeActivities.AsNoTracking().AnyAsync(a => a.Id == id && a.IsActive, cancellationToken)
            ? Result.Success()
            : TimeErrors.EntryInvalid("نوع النشاط غير موجود أو معطّل.");
    }

    /// <summary>The entry with its item and project, for changing (404 when the project is hidden).</summary>
    public static async Task<Result<(TimeEntry Entry, GuardedWorkItem Guarded)>> LoadAsync(
        IApplicationDbContext db, IUserContext user, IAccessService access, ISecurityEventLog securityLog, Guid id, CancellationToken cancellationToken)
    {
        var entry = await db.TimeEntries.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (entry is null)
        {
            return TimeErrors.EntryNotFound;
        }

        var guarded = await WorkItemGuard.ReadAsync(db, user, access, securityLog, entry.WorkItemId, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error == WorkItemErrors.NotFound ? TimeErrors.EntryNotFound : guarded.Error;
        }

        return (entry, guarded.Value);
    }
}
