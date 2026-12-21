using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.TimeEntries.Common;

/// <summary>R2: what time a caller may read, and the rows as responses.</summary>
internal static class TimeEntryReader
{
    /// <summary>Your own entries always; everyone's in the projects where you hold time.view (or system-wide).</summary>
    public static IQueryable<TimeEntry> VisibleTo(this IQueryable<TimeEntry> entries, UserAccess caller)
    {
        if (caller.Has(Permissions.TimeView))
        {
            return entries;
        }

        var projects = caller.Denied.Contains(Permissions.TimeView)
            ? []
            : caller.ProjectPermissions.Where(p => p.Value.Contains(Permissions.TimeView)).Select(p => p.Key).ToList();
        var me = caller.UserId;
        return entries.Where(e => e.UserId == me || projects.Contains(e.ProjectId));
    }

    public static async Task<List<TimeEntryResponse>> ToResponsesAsync(IApplicationDbContext db, IQueryable<TimeEntry> entries, CancellationToken cancellationToken) =>
        await entries
            .Select(e => new TimeEntryResponse(
                e.Id, e.WorkItemId, e.ProjectId, e.UserId,
                db.Users.Where(u => u.Id == e.UserId).Select(u => u.Name).FirstOrDefault() ?? string.Empty,
                e.SpentOn, e.Hours, e.ActivityId,
                db.TimeActivities.Where(a => a.Id == e.ActivityId).Select(a => a.Name).FirstOrDefault(),
                e.Comment, e.LoggedBy, e.CreatedAt, e.Version))
            .ToListAsync(cancellationToken);
}
