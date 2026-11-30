using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentArchive;

internal sealed class GetDepartmentArchiveQueryHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : IQueryHandler<GetDepartmentArchiveQuery, PagedList<DepartmentArchiveRow>>
{
    public async ValueTask<Result<PagedList<DepartmentArchiveRow>>> Handle(
        GetDepartmentArchiveQuery query, CancellationToken cancellationToken)
    {
        var caller = await DepartmentAccess.RequireViewAsync(db, currentUser, access, securityLog, query.Id, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error; // R14
        }

        if (!await db.Departments.AnyAsync(d => d.Id == query.Id, cancellationToken))
        {
            return DepartmentErrors.NotFound;
        }

        var items = DepartmentWork.Ever(db, caller.Value, query.Id, query.Filter);
        if (!query.IncludeArchived)
        {
            items = items.Where(i => !i.IsArchived);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var upper = term.ToUpperInvariant();
            items = items.Where(i => i.Ref.Contains(upper) || i.Title.Contains(term));
        }

        var total = await items.CountAsync(cancellationToken);
        var page = await Sort(items, query).Skip(query.Page.Skip).Take(query.Page.Take).ToListAsync(cancellationToken);
        var rows = await RowsAsync(page, query.Id, caller.Value, cancellationToken);
        return new PagedList<DepartmentArchiveRow>(rows, Math.Max(query.Page.Page, 1), query.Page.Take, total);
    }

    /// <summary>The page items with what hangs on them, each loaded once for the whole page.</summary>
    private async Task<List<DepartmentArchiveRow>> RowsAsync(
        List<WorkItem> page, Guid departmentId, UserAccess caller, CancellationToken cancellationToken)
    {
        if (page.Count == 0)
        {
            return [];
        }

        var itemIds = page.Select(i => i.Id).ToList();
        var periods = (await db.WorkItemAssignments.AsNoTracking()
                .Where(a => a.DepartmentId == departmentId && itemIds.Contains(a.WorkItemId))
                .OrderBy(a => a.AssignedAt).ThenBy(a => a.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(
                a => a.WorkItemId,
                a => new DepartmentArchiveAssignee(a.UserId, a.AssignedAt, a.UnassignedAt, a.UnassignedAt is null));

        var projectIds = page.Select(i => i.ProjectId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking()
            .Where(p => projectIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);

        var statusIds = page.Select(i => i.StatusId).Distinct().ToList();
        var categories = await db.Statuses.AsNoTracking()
            .Where(s => statusIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Category, cancellationToken);

        var today = RiyadhClock.Today(time);
        return
        [
            .. page.Select(i =>
            {
                var category = categories.GetValueOrDefault(i.StatusId, StatusCategory.NotStarted);
                var overdue = i.DueDate < today && category is not (StatusCategory.Done or StatusCategory.Cancelled);
                return new DepartmentArchiveRow(
                    i.Id, i.Ref, i.Title, i.ProjectId, projects.GetValueOrDefault(i.ProjectId, string.Empty), i.TypeId, i.StatusId, category,
                    i.Priority, i.DueDate, i.CompletedAt, i.IsArchived, overdue, CanOpen(caller, i.ProjectId), [.. periods[i.Id]]);
            }),
        ];
    }

    /// <summary>What opening the item takes (<c>WorkItemGuard</c>): seeing its project, and tasks.view in it.</summary>
    private static bool CanOpen(UserAccess caller, Guid projectId) =>
        caller.Can(Permissions.ProjectsView, projectId) && caller.Can(Permissions.TasksView, projectId);

    /// <summary>Items without the date sorted by come last in both directions.</summary>
    private IQueryable<WorkItem> Sort(IQueryable<WorkItem> items, GetDepartmentArchiveQuery query)
    {
        var d = query.Descending;
        IOrderedQueryable<WorkItem> ordered = (query.Sort?.ToLowerInvariant()) switch
        {
            "createdat" => d ? items.OrderByDescending(i => i.CreatedAt) : items.OrderBy(i => i.CreatedAt),
            "ref" => d ? items.OrderByDescending(i => i.Ref) : items.OrderBy(i => i.Ref),
            "title" => d ? items.OrderByDescending(i => i.Title) : items.OrderBy(i => i.Title),
            "duedate" => d
                ? items.OrderBy(i => i.DueDate == null).ThenByDescending(i => i.DueDate)
                : items.OrderBy(i => i.DueDate == null).ThenBy(i => i.DueDate),
            "completedat" => d
                ? items.OrderBy(i => i.CompletedAt == null).ThenByDescending(i => i.CompletedAt)
                : items.OrderBy(i => i.CompletedAt == null).ThenBy(i => i.CompletedAt),
            "status" => d
                ? items.OrderByDescending(i => db.Statuses.Where(s => s.Id == i.StatusId).Select(s => s.SortOrder).FirstOrDefault())
                : items.OrderBy(i => db.Statuses.Where(s => s.Id == i.StatusId).Select(s => s.SortOrder).FirstOrDefault()),
            _ => items.OrderByDescending(i => i.CreatedAt),
        };

        return ordered.ThenBy(i => i.Id);
    }
}
