using Ipm.Application.Abstractions.Data;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Watchers.Common;

internal static class WatcherList
{
    /// <summary>The watchers of an item, the earliest first.</summary>
    public static async Task<IReadOnlyList<WatcherResponse>> LoadAsync(IApplicationDbContext db, Guid workItemId, CancellationToken cancellationToken)
    {
        var rows = await db.WorkItemWatchers.AsNoTracking()
            .Where(w => w.WorkItemId == workItemId)
            .Join(db.Users.AsNoTracking(), w => w.UserId, u => u.Id, (w, u) => new { w.UserId, u.Name, w.CreatedAt })
            .OrderBy(w => w.CreatedAt)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new WatcherResponse(r.UserId, r.Name, r.CreatedAt))];
    }
}
