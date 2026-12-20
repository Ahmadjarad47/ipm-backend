using Ipm.Application.Abstractions.Authentication;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>
/// Spec 16 R3: who sees a meeting. Holders of meetings.view in the project see all its meetings; a participant always sees their meeting.
/// Either way the project itself must be visible to the caller.
/// </summary>
internal static class MeetingVisibility
{
    public static bool CanSee(UserAccess caller, Meeting meeting) =>
        caller.Can(Permissions.ProjectsView, meeting.ProjectId)
        && (caller.Can(Permissions.MeetingsView, meeting.ProjectId) || meeting.Participants.Any(p => p.UserId == caller.UserId));

    public static IQueryable<Meeting> VisibleTo(this IQueryable<Meeting> meetings, UserAccess caller)
    {
        var allProjects = caller.Has(Permissions.ProjectsView);
        if (allProjects && caller.Has(Permissions.MeetingsView))
        {
            return meetings;
        }

        // Any grant that is not system-wide comes from a project role, so the member projects are the only other candidates.
        var withMeetings = caller.ProjectPermissions.Keys
            .Where(p => caller.Can(Permissions.ProjectsView, p) && caller.Can(Permissions.MeetingsView, p)).ToList();
        var seen = caller.ProjectPermissions.Keys.Where(p => caller.Can(Permissions.ProjectsView, p)).ToList();
        var me = caller.UserId;
        var denied = caller.Denied.Contains(Permissions.ProjectsView);
        return meetings.Where(m => withMeetings.Contains(m.ProjectId)
            || (m.Participants.Any(p => p.UserId == me) && !denied && (allProjects || seen.Contains(m.ProjectId))));
    }
}
