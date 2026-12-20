using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>Spec 16.1: meetings as responses.</summary>
internal static class MeetingReader
{
    public static async Task<List<MeetingSummaryResponse>> SummariesAsync(
        IApplicationDbContext db, IQueryable<Meeting> meetings, Guid me, CancellationToken cancellationToken) =>
        await meetings
            .Select(m => new MeetingSummaryResponse(
                m.Id, m.ProjectId,
                db.Projects.Where(p => p.Id == m.ProjectId).Select(p => p.Code).FirstOrDefault() ?? string.Empty,
                m.Title, m.Location, m.StartsAt, m.DurationMinutes, m.State, m.AuthorId,
                db.Users.Where(u => u.Id == m.AuthorId).Select(u => u.Name).FirstOrDefault() ?? string.Empty,
                m.Participants.Count, m.Agenda.Count, m.Participants.Any(p => p.UserId == me && p.Invited), m.Version))
            .ToListAsync(cancellationToken);

    /// <summary>The meeting with its participants and agenda, read again after a change.</summary>
    public static async Task<MeetingResponse> DetailAsync(IApplicationDbContext db, Guid id, UserAccess caller, CancellationToken cancellationToken)
    {
        var meeting = await db.Meetings.AsNoTracking().Include(m => m.Participants).Include(m => m.Agenda).SingleAsync(m => m.Id == id, cancellationToken);
        var summary = (await SummariesAsync(db, db.Meetings.AsNoTracking().Where(m => m.Id == id), caller.UserId, cancellationToken)).Single();

        var userIds = meeting.Participants.Select(p => p.UserId).Concat(meeting.Agenda.Where(a => a.PresenterId != null).Select(a => a.PresenterId!.Value)).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);
        var itemIds = meeting.Agenda.Where(a => a.WorkItemId != null).Select(a => a.WorkItemId!.Value).Distinct().ToList();
        var items = caller.Can(Permissions.TasksView, meeting.ProjectId) && itemIds.Count > 0
            ? await db.WorkItems.AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => (i.Ref, i.Title), cancellationToken)
            : [];

        return new MeetingResponse(
            summary.Id, summary.ProjectId, summary.ProjectCode, summary.Title, summary.Location, summary.StartsAt, summary.DurationMinutes, summary.State,
            summary.AuthorId, summary.AuthorName, summary.ParticipantCount, summary.AgendaCount, summary.IsInvited, summary.Version,
            [.. meeting.Participants
                .OrderBy(p => names.GetValueOrDefault(p.UserId, string.Empty), StringComparer.Ordinal)
                .Select(p => new MeetingParticipantResponse(p.UserId, names.GetValueOrDefault(p.UserId, string.Empty), p.Invited, p.Attended))],
            [.. meeting.Agenda
                .OrderBy(a => a.Position)
                .Select(a => new MeetingAgendaItemResponse(
                    a.Id, a.Title, a.Notes, a.DurationMinutes, a.PresenterId,
                    a.PresenterId is { } presenter ? names.GetValueOrDefault(presenter) : null,
                    a.WorkItemId,
                    a.WorkItemId is { } w && items.TryGetValue(w, out var item) ? item.Ref : null,
                    a.WorkItemId is { } w2 && items.TryGetValue(w2, out var item2) ? item2.Title : null,
                    a.Position, a.InBacklog, a.Outcome))],
            meeting.WatcherIds);
    }
}
