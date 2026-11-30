using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartments;

internal sealed class GetDepartmentsQueryHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetDepartmentsQuery, PagedList<DepartmentListItem>>
{
    public async ValueTask<Result<PagedList<DepartmentListItem>>> Handle(GetDepartmentsQuery query, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(currentUser, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var departments = db.Departments.AsNoTracking();

        // view_all and manage see every department; view alone only the caller's own; anyone else is refused.
        if (!caller.Value.Has(Permissions.DepartmentsViewAll) && !caller.Value.Has(Permissions.DepartmentsManage))
        {
            if (!caller.Value.Has(Permissions.DepartmentsView))
            {
                return await DepartmentAccess.DenyAsync(caller.Value, securityLog, cancellationToken);
            }

            var own = await DepartmentAccess.CallerDepartmentIdAsync(db, caller.Value, cancellationToken);
            departments = departments.Where(d => d.Id == own);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = Department.Normalize(query.Search);
            departments = departments.Where(d => d.NormalizedName.Contains(term));
        }

        if (query.Active is { } active)
        {
            departments = departments.Where(d => d.IsActive == active);
        }

        var total = await departments.CountAsync(cancellationToken);
        var items = await departments
            .OrderBy(d => d.Name).ThenBy(d => d.Id)
            .Skip(query.Page.Skip)
            .Take(query.Page.Take)
            .Select(d => new DepartmentListItem(
                d.Id, d.Name, d.Description, d.IsActive, d.IsDefault, db.Users.Count(u => u.DepartmentId == d.Id && u.IsActive)))
            .ToListAsync(cancellationToken);

        return new PagedList<DepartmentListItem>(items, Math.Max(query.Page.Page, 1), query.Page.Take, total);
    }
}
