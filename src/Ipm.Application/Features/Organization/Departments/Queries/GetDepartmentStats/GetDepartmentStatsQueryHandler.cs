using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentStats;

internal sealed class GetDepartmentStatsQueryHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : IQueryHandler<GetDepartmentStatsQuery, DepartmentStatsResponse>
{
    /// <summary>The items of one group (a project or a person) that share a status category and whether their due date has passed.</summary>
    private sealed record Slice(Guid Group, StatusCategory Category, bool PastDue, int Count)
    {
        /// <summary>The definition of spec 09: past due and neither done nor cancelled. The completion time plays no part.</summary>
        public bool Overdue => PastDue && Category is not (StatusCategory.Done or StatusCategory.Cancelled);
    }

    public async ValueTask<Result<DepartmentStatsResponse>> Handle(GetDepartmentStatsQuery query, CancellationToken cancellationToken)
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

        var today = RiyadhClock.Today(time);
        var items = DepartmentWork.Current(db, caller.Value, query.Id, query.Filter);

        // One count in the database per project, category and lateness; every total below adds them up.
        var projectSlices = (await (
                    from i in items
                    join s in db.Statuses on i.StatusId equals s.Id
                    group i by new { i.ProjectId, s.Category, PastDue = i.DueDate != null && i.DueDate < today }
                    into g
                    select new { g.Key.ProjectId, g.Key.Category, g.Key.PastDue, Count = g.Count() })
                .ToListAsync(cancellationToken))
            .Select(r => new Slice(r.ProjectId, r.Category, r.PastDue, r.Count))
            .ToList();

        // A person has one open period per item, so each of their items is counted once.
        var employeeSlices = (await (
                    from i in items
                    join a in DepartmentWork.OpenPeriods(db, query.Id, query.Filter) on i.Id equals a.WorkItemId
                    join s in db.Statuses on i.StatusId equals s.Id
                    group i by new { a.UserId, s.Category, PastDue = i.DueDate != null && i.DueDate < today }
                    into g
                    select new { g.Key.UserId, g.Key.Category, g.Key.PastDue, Count = g.Count() })
                .ToListAsync(cancellationToken))
            .Select(r => new Slice(r.UserId, r.Category, r.PastDue, r.Count))
            .ToList();

        var projectIds = projectSlices.Select(s => s.Group).Distinct().ToList();
        var names = await db.Projects.AsNoTracking()
            .Where(p => projectIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);

        var byProject = projectSlices.GroupBy(s => s.Group)
            .Select(g => new DepartmentProjectStats(
                g.Key, names.GetValueOrDefault(g.Key, string.Empty), g.Sum(s => s.Count), Done(g), Late(g)))
            .OrderByDescending(p => p.Total).ThenBy(p => p.ProjectName, StringComparer.Ordinal).ThenBy(p => p.ProjectId)
            .ToList();
        var byEmployee = employeeSlices.GroupBy(s => s.Group)
            .Select(g => new DepartmentEmployeeStats(g.Key, g.Sum(s => s.Count), Done(g), Late(g)))
            .OrderByDescending(e => e.Total).ThenBy(e => e.UserId)
            .ToList();

        int In(params StatusCategory[] categories) => projectSlices.Where(s => categories.Contains(s.Category)).Sum(s => s.Count);

        return new DepartmentStatsResponse(
            projectSlices.Sum(s => s.Count),
            In(StatusCategory.NotStarted),
            In(StatusCategory.Active, StatusCategory.Blocked),
            In(StatusCategory.Done),
            In(StatusCategory.Cancelled),
            Late(projectSlices),
            Enum.GetValues<StatusCategory>().ToDictionary(StatusCategories.Key, c => In(c)),
            byProject,
            byEmployee);
    }

    private static int Done(IEnumerable<Slice> slices) => slices.Where(s => s.Category == StatusCategory.Done).Sum(s => s.Count);

    private static int Late(IEnumerable<Slice> slices) => slices.Where(s => s.Overdue).Sum(s => s.Count);
}
