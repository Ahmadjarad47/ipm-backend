using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>Spec 16 R2 and R4: the checks that need the database.</summary>
internal static class MeetingChecks
{
    /// <summary>R2: every participant is an active member of the project, or someone who sees every project (an administrator).</summary>
    public static async Task<Result> EnsureParticipantsAsync(
        IApplicationDbContext db, IAccessService access, Project project, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Distinct().Count() != userIds.Count)
        {
            return MeetingErrors.ParticipantsInvalid("يوجد مستخدم مكرر في قائمة المدعوين.");
        }

        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);
        foreach (var userId in userIds)
        {
            if (!users.TryGetValue(userId, out var name))
            {
                return MeetingErrors.ParticipantsInvalid("أحد المستخدمين المختارين غير موجود.");
            }

            if (project.Members.Any(m => m.UserId == userId))
            {
                continue;
            }

            var other = await access.GetAsync(userId, cancellationToken);
            if (other is not { IsActive: true } || !other.Has(Permissions.ProjectsView))
            {
                return MeetingErrors.ParticipantsInvalid($"«{name}» ليس عضواً في المشروع.");
            }
        }

        return Result.Success();
    }

    /// <summary>
    /// R4: a linked work item is of the same project and visible to the caller; the presenter is a participant of the meeting or a member of
    /// the project. Then the values as the domain takes them.
    /// </summary>
    public static async Task<Result<AgendaItemSpec>> EnsureAgendaItemAsync(
        IApplicationDbContext db, UserAccess caller, Meeting meeting, Project project, AgendaItemInput input, MeetingAgendaItem? current,
        CancellationToken cancellationToken)
    {
        if (input.WorkItemId is { } itemId && itemId != current?.WorkItemId)
        {
            var itemProject = await db.WorkItems.AsNoTracking().Where(i => i.Id == itemId).Select(i => (Guid?)i.ProjectId).SingleOrDefaultAsync(cancellationToken);
            if (itemProject != meeting.ProjectId || !caller.Can(Permissions.TasksView, meeting.ProjectId))
            {
                return MeetingErrors.AgendaInvalid("العمل المربوط لازم يكون من نفس المشروع ومرئياً لك.");
            }
        }

        if (input.PresenterId is { } presenter && presenter != current?.PresenterId
            && meeting.Participants.All(p => p.UserId != presenter) && project.Members.All(m => m.UserId != presenter))
        {
            return MeetingErrors.AgendaInvalid("المقدّم لازم يكون مدعواً للاجتماع أو عضواً في المشروع.");
        }

        return new AgendaItemSpec(
            input.Title, input.Notes, input.DurationMinutes, input.PresenterId, input.WorkItemId, input.InBacklog ?? current?.InBacklog ?? false, input.Outcome);
    }
}
