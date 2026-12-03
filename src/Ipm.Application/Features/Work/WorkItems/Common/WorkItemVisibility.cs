using Ipm.Application.Abstractions.Authentication;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>Which work items a caller sees: the single tasks.view rule that every list of items shares, so two lists can never disagree.</summary>
internal static class WorkItemVisibility
{
    /// <summary>
    /// A holder of tasks.view in the system sees the items of every project; anyone else only those of the projects whose role there grants it
    /// (an explicit system denial hides all).
    /// </summary>
    public static IQueryable<WorkItem> VisibleTo(this IQueryable<WorkItem> items, UserAccess caller)
    {
        if (caller.Has(Permissions.TasksView))
        {
            return items;
        }

        var visible = caller.Denied.Contains(Permissions.TasksView)
            ? []
            : caller.ProjectPermissions.Where(p => p.Value.Contains(Permissions.TasksView)).Select(p => p.Key).ToList();
        return items.Where(i => visible.Contains(i.ProjectId));
    }
}
