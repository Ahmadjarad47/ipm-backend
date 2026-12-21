using Ipm.Application.Abstractions.Data;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>Spec 14: what the details page shows beyond the row itself (parent totals, watchers, attachments).</summary>
internal static class WorkItemDetails
{
    public static async Task<WorkItemResponse> WithDetailsAsync(
        this WorkItemResponse response, IApplicationDbContext db, Guid callerId, CancellationToken cancellationToken)
    {
        var totals = await WorkItemProgress.TotalsAsync(db, response.ProjectId, [response.Id], cancellationToken); // R15
        var watchers = await db.WorkItemWatchers.AsNoTracking().Where(w => w.WorkItemId == response.Id).Select(w => w.UserId).ToListAsync(cancellationToken);
        var attachments = await db.WorkItemAttachments.AsNoTracking().CountAsync(a => a.WorkItemId == response.Id && a.DeletedAt == null, cancellationToken);
        var spent = await db.TimeEntries.AsNoTracking().Where(e => e.WorkItemId == response.Id).SumAsync(e => (decimal?)e.Hours, cancellationToken) ?? 0; // spec 15 R4
        return response with
        {
            Totals = totals.GetValueOrDefault(response.Id),
            WatcherCount = watchers.Count,
            IsWatching = watchers.Contains(callerId),
            AttachmentCount = attachments,
            SpentHours = spent,
        };
    }
}
