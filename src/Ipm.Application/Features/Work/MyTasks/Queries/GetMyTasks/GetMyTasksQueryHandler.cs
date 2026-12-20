using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Abstractions.Settings;
using Ipm.Application.Common;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.MyTasks.Queries.GetMyTasks;

internal sealed class GetMyTasksQueryHandler(IApplicationDbContext db, IOrganizationSettings settings, IUserContext currentUser, IAccessService access, TimeProvider time)
    : IQueryHandler<GetMyTasksQuery, MyTasksResponse>
{
    public const string OpenState = "open";
    public const string DoneState = "done";

    public async ValueTask<Result<MyTasksResponse>> Handle(GetMyTasksQuery query, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(currentUser, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var me = caller.Value.UserId;
        var today = RiyadhClock.Today(time);
        var weekEnd = RiyadhClock.EndOfWeek(today);

        // The caller's tasks in the projects they may see, by the same rule as GET /work-items.
        var mine = db.WorkItems.AsNoTracking().VisibleTo(caller.Value).Where(i => !i.IsArchived && i.AssigneeIds.Contains(me));
        var open = mine.Where(i => !db.Statuses.Any(s => s.Id == i.StatusId && (s.Category == StatusCategory.Done || s.Category == StatusCategory.Cancelled)));
        var closed = mine.Where(i => db.Statuses.Any(s => s.Id == i.StatusId && (s.Category == StatusCategory.Done || s.Category == StatusCategory.Cancelled)));

        var summary = await SummaryAsync(open, closed, today, weekEnd, cancellationToken);

        var wantsDone = string.Equals(query.State, DoneState, StringComparison.OrdinalIgnoreCase);
        var items = Filter(wantsDone ? closed : open, query);
        var total = await items.CountAsync(cancellationToken);
        var rows = await Sort(items, wantsDone).Skip(query.Page.Skip).Take(query.Page.Take).ToListAsync(cancellationToken);

        var statusIds = rows.Select(i => i.StatusId).Distinct().ToList();
        var categories = await db.Statuses.AsNoTracking().Where(s => statusIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Category, cancellationToken);
        var projectIds = rows.Select(i => i.ProjectId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking().Where(p => projectIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => (p.Code, p.Name), cancellationToken);

        // Part 07 R13: the development indicator, only for the projects where the caller may see Git.
        var withGit = rows.Where(i => caller.Value.Can(Permissions.GitView, i.ProjectId)).ToList();
        var dev = await DevIndicators.LoadAsync(db, withGit, cancellationToken);

        var workingDays = (await settings.GetAsync(cancellationToken)).EffectiveWorkingDays(); // spec 16 R13
        var page = rows.Select(i =>
        {
            var response = dev.TryGetValue(i.Id, out var d) ? i.ToResponse(workingDays) with { Dev = d } : i.ToResponse(workingDays);
            var (code, name) = projects[i.ProjectId];
            return MyTaskItem.From(response, code, name, categories[i.StatusId], wantsDone ? null : Bucket(i.DueDate, today, weekEnd));
        }).ToList();

        return new MyTasksResponse(new PagedList<MyTaskItem>(page, Math.Max(query.Page.Page, 1), query.Page.Take, total), summary);
    }

    private async Task<MyTasksSummary> SummaryAsync(IQueryable<WorkItem> open, IQueryable<WorkItem> closed, DateOnly today, DateOnly weekEnd, CancellationToken cancellationToken)
    {
        var openCount = await open.CountAsync(cancellationToken);
        var overdue = await open.CountAsync(i => i.DueDate < today, cancellationToken);
        var dueToday = await open.CountAsync(i => i.DueDate == today, cancellationToken);
        var dueThisWeek = await open.CountAsync(i => i.DueDate > today && i.DueDate <= weekEnd, cancellationToken);
        var done = await closed.CountAsync(cancellationToken);

        var openByProject = await open.GroupBy(i => i.ProjectId).Select(g => new { ProjectId = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        var closedProjects = await closed.Select(i => i.ProjectId).Distinct().ToListAsync(cancellationToken);
        var ids = openByProject.Select(p => p.ProjectId).Union(closedProjects).ToList();
        var names = await db.Projects.AsNoTracking().Where(p => ids.Contains(p.Id)).Select(p => new { p.Id, p.Code, p.Name }).ToListAsync(cancellationToken);
        var byProject = names
            .OrderBy(p => p.Code, StringComparer.Ordinal)
            .Select(p => new MyTaskProject(p.Id, p.Code, p.Name, openByProject.FirstOrDefault(o => o.ProjectId == p.Id)?.Count ?? 0))
            .ToList();

        return new MyTasksSummary(openCount, overdue, dueToday, dueThisWeek, done, byProject);
    }

    private static IQueryable<WorkItem> Filter(IQueryable<WorkItem> items, GetMyTasksQuery query)
    {
        if (query.ProjectId is { } projectId)
        {
            items = items.Where(i => i.ProjectId == projectId);
        }

        if (query.Priorities.Count > 0)
        {
            var priorities = query.Priorities.Select(p => Enum.Parse<Priority>(p, ignoreCase: true)).ToList();
            items = items.Where(i => priorities.Contains(i.Priority));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var upper = term.ToUpperInvariant();
            items = items.Where(i => i.Ref.Contains(upper) || i.Title.Contains(term));
        }

        return items;
    }

    /// <summary>Open: nearest due date first, none last, then the higher priority, then the id. Done: the latest completed (or last changed) first.</summary>
    private static IQueryable<WorkItem> Sort(IQueryable<WorkItem> items, bool done) => done
        ? items.OrderByDescending(i => i.CompletedAt ?? i.UpdatedAt ?? i.CreatedAt).ThenBy(i => i.Id)
        : items.OrderBy(i => i.DueDate == null).ThenBy(i => i.DueDate).ThenByDescending(WorkItemOrdering.PriorityRank).ThenBy(i => i.Id);

    private static string Bucket(DateOnly? due, DateOnly today, DateOnly weekEnd) => due switch
    {
        null => "none",
        { } d when d < today => "overdue",
        { } d when d == today => "today",
        { } d when d <= weekEnd => "week",
        _ => "later",
    };
}
