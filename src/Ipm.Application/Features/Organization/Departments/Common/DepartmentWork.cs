using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>
/// The work of a department as one caller may count it: the single place the archive and the dashboard build their query, so the rows and
/// every number follow the same visibility (spec 12 R13) and the same filters. Whether the caller may view the department at all (R14) is
/// checked before.
/// </summary>
internal static class DepartmentWork
{
    /// <summary>R8, the archive: every item with any assignment period in the department (of <c>assigneeId</c>, when filtered).</summary>
    public static IQueryable<WorkItem> Ever(IApplicationDbContext db, UserAccess caller, Guid departmentId, DepartmentWorkFilter filter)
    {
        var periods = Periods(db, departmentId, filter);
        return Filtered(db, caller, filter).Where(i => periods.Any(a => a.WorkItemId == i.Id));
    }

    /// <summary>R9, the dashboard: the items with an open period in the department, not archived, in a project that is not archived.</summary>
    public static IQueryable<WorkItem> Current(IApplicationDbContext db, UserAccess caller, Guid departmentId, DepartmentWorkFilter filter)
    {
        var open = OpenPeriods(db, departmentId, filter);
        return Filtered(db, caller, filter)
            .Where(i => !i.IsArchived
                && db.Projects.Any(p => p.Id == i.ProjectId && !p.IsArchived)
                && open.Any(a => a.WorkItemId == i.Id));
    }

    /// <summary>The open assignment periods of the department (of <c>assigneeId</c>, when filtered).</summary>
    public static IQueryable<WorkItemAssignment> OpenPeriods(IApplicationDbContext db, Guid departmentId, DepartmentWorkFilter filter) =>
        Periods(db, departmentId, filter).Where(a => a.UnassignedAt == null);

    private static IQueryable<WorkItemAssignment> Periods(IApplicationDbContext db, Guid departmentId, DepartmentWorkFilter filter)
    {
        var periods = db.WorkItemAssignments.AsNoTracking().Where(a => a.DepartmentId == departmentId);
        if (filter.AssigneeId is { } assigneeId)
        {
            periods = periods.Where(a => a.UserId == assigneeId);
        }

        return periods;
    }

    /// <summary>What the caller may see (R13), narrowed by the project, category and period filters. A hidden project gives nothing.</summary>
    private static IQueryable<WorkItem> Filtered(IApplicationDbContext db, UserAccess caller, DepartmentWorkFilter filter)
    {
        IQueryable<WorkItem> items = db.WorkItems.AsNoTracking();

        // R13: an explicit system denial of tasks.view hides all work, the opt-in widening included. Otherwise tasks.view in the system or
        // departments.tasks.view see everything, and anyone else only the projects whose role grants tasks.view (as GET /work-items does).
        if (caller.Denied.Contains(Permissions.TasksView))
        {
            items = items.Where(_ => false);
        }
        else if (!caller.Has(Permissions.TasksView) && !caller.Has(Permissions.DepartmentsTasksView))
        {
            var visible = caller.ProjectPermissions.Where(p => p.Value.Contains(Permissions.TasksView)).Select(p => p.Key).ToList();
            items = items.Where(i => visible.Contains(i.ProjectId));
        }

        if (filter.ProjectId is { } projectId)
        {
            items = items.Where(i => i.ProjectId == projectId);
        }

        var categories = StatusCategories.Parse(filter.StatusCategory) ?? [];
        if (categories.Count > 0)
        {
            items = items.Where(i => db.Statuses.Any(s => s.Id == i.StatusId && categories.Contains(s.Category)));
        }

        // R12: the item span [start date or creation, due date or last change] overlaps the period.
        if (filter.To is { } to)
        {
            var end = RiyadhClock.EndOfDay(to);
            items = items.Where(i => i.StartDate != null ? i.StartDate <= to : i.CreatedAt < end);
        }

        if (filter.From is { } from)
        {
            var start = RiyadhClock.StartOfDay(from);
            items = items.Where(i => i.DueDate != null ? i.DueDate >= from : (i.UpdatedAt ?? i.CreatedAt) >= start);
        }

        return items;
    }
}
