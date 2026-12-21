using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Config;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>Spec 14 R14, R15: progress that follows the status, and the totals of a parent over all its descendants.</summary>
internal static class WorkItemProgress
{
    /// <summary>R14: the organization setting (one row).</summary>
    public static async Task<bool> FollowsStatusAsync(IApplicationDbContext db, CancellationToken cancellationToken) =>
        await db.Settings.AsNoTracking().Select(s => s.ProgressMode).FirstOrDefaultAsync(cancellationToken) == ProgressMode.Status;

    /// <summary>R14: after a move, or at creation, the item takes the progress of its status when progress follows the status.</summary>
    public static async Task ApplyStatusAsync(IApplicationDbContext db, WorkItem item, Status status, CancellationToken cancellationToken)
    {
        if (await FollowsStatusAsync(db, cancellationToken))
        {
            item.SetProgressFromStatus(status.ProgressPercent);
        }
    }

    /// <summary>
    /// R15: the totals of every item of <paramref name="parentIds"/> that has descendants (not archived): the sum of the hours, and the
    /// progress weighted by the estimate (OpenProject's work weighted average); without any estimate, the plain average.
    /// </summary>
    public static async Task<Dictionary<Guid, WorkItemTotals>> TotalsAsync(
        IApplicationDbContext db, Guid projectId, IReadOnlyCollection<Guid> parentIds, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, WorkItemTotals>();
        if (parentIds.Count == 0)
        {
            return result;
        }

        var rows = await db.WorkItems.AsNoTracking()
            .Where(i => i.ProjectId == projectId && !i.IsArchived)
            .Select(i => new Row(i.Id, i.ParentId, i.EstimateHours, i.RemainingHours, i.ProgressPercent))
            .ToListAsync(cancellationToken);
        var children = rows.Where(r => r.ParentId is not null).ToLookup(r => r.ParentId!.Value);
        var spent = await db.TimeEntries.AsNoTracking()
            .Where(e => e.ProjectId == projectId)
            .GroupBy(e => e.WorkItemId)
            .Select(g => new { g.Key, Hours = g.Sum(e => e.Hours) })
            .ToDictionaryAsync(g => g.Key, g => g.Hours, cancellationToken);
        foreach (var parentId in parentIds.Where(children.Contains))
        {
            var descendants = Descendants(parentId, children);
            if (descendants.Count == 0)
            {
                continue;
            }

            var estimate = Sum(descendants.Select(d => d.Estimate));
            var remaining = Sum(descendants.Select(d => d.Remaining));
            var spentTotal = descendants.Sum(d => spent.GetValueOrDefault(d.Id));
            result[parentId] = new WorkItemTotals(estimate, remaining, Weighted(descendants), spentTotal == 0 ? null : spentTotal); // spec 15 R4
        }

        return result;
    }

    private static List<Row> Descendants(Guid parentId, ILookup<Guid, Row> children)
    {
        var found = new List<Row>();
        var seen = new HashSet<Guid> { parentId };
        var queue = new Queue<Guid>([parentId]);
        while (queue.Count > 0)
        {
            foreach (var child in children[queue.Dequeue()].Where(c => seen.Add(c.Id)))
            {
                found.Add(child);
                queue.Enqueue(child.Id);
            }
        }

        return found;
    }

    private static decimal? Sum(IEnumerable<decimal?> values)
    {
        var list = values.Where(v => v is not null).Select(v => v!.Value).ToList();
        return list.Count == 0 ? null : list.Sum();
    }

    private static int? Weighted(IReadOnlyList<Row> rows)
    {
        var weighted = rows.Where(r => r.Estimate is > 0).ToList();
        if (weighted.Count > 0)
        {
            var work = weighted.Sum(r => r.Estimate!.Value);
            var done = weighted.Sum(r => r.Estimate!.Value * (r.Progress ?? 0) / 100m);
            return (int)Math.Round(done * 100m / work, MidpointRounding.AwayFromZero);
        }

        var plain = rows.Where(r => r.Progress is not null).ToList();
        return plain.Count == 0 ? null : (int)Math.Round(plain.Average(r => (decimal)r.Progress!.Value), MidpointRounding.AwayFromZero);
    }

    private sealed record Row(Guid Id, Guid? ParentId, decimal? Estimate, decimal? Remaining, int? Progress);
}
