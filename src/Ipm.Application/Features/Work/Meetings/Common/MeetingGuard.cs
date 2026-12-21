using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>
/// Spec 16 R1, R3: a meeting the caller cannot see is a 404 (so it cannot be probed for); one they see but may not manage is a 403, and the
/// refusal is written to the security events. Changes also need a project that is not archived.
/// </summary>
internal static class MeetingGuard
{
    public static Task<Result<GuardedMeeting>> ReadAsync(
        IApplicationDbContext db, IUserContext user, IAccessService access, ISecurityEventLog securityLog, Guid id, CancellationToken cancellationToken) =>
        LoadAsync(db, user, access, securityLog, id, manage: false, cancellationToken);

    /// <summary>The meeting (tracked, with participants and agenda) for changing: meetings.manage, and a project that is not archived.</summary>
    public static Task<Result<GuardedMeeting>> ChangeAsync(
        IApplicationDbContext db, IUserContext user, IAccessService access, ISecurityEventLog securityLog, Guid id, CancellationToken cancellationToken) =>
        LoadAsync(db, user, access, securityLog, id, manage: true, cancellationToken);

    private static async Task<Result<GuardedMeeting>> LoadAsync(
        IApplicationDbContext db, IUserContext user, IAccessService access, ISecurityEventLog securityLog, Guid id, bool manage, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(user, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var meetings = manage ? db.Meetings.AsQueryable() : db.Meetings.AsNoTracking();
        var meeting = await meetings.Include(m => m.Participants).Include(m => m.Agenda).SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (meeting is null || !MeetingVisibility.CanSee(caller.Value, meeting))
        {
            return MeetingErrors.NotFound; // R3
        }

        var project = await db.Projects.AsNoTracking().Include(p => p.Members).SingleAsync(p => p.Id == meeting.ProjectId, cancellationToken);
        if (manage)
        {
            var allowed = await WorkItemGuard.RequireAsync(caller.Value, project.Id, Permissions.MeetingsManage, securityLog, cancellationToken); // R1
            if (allowed.IsFailure)
            {
                return allowed.Error;
            }

            var editable = project.EnsureEditable(); // R1
            if (editable.IsFailure)
            {
                return editable.Error;
            }
        }

        return new GuardedMeeting(meeting, project, caller.Value);
    }
}
