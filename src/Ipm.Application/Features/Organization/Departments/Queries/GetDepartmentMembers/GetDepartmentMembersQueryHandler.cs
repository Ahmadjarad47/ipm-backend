using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentMembers;

internal sealed class GetDepartmentMembersQueryHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetDepartmentMembersQuery, PagedList<DepartmentMemberResponse>>
{
    public async ValueTask<Result<PagedList<DepartmentMemberResponse>>> Handle(
        GetDepartmentMembersQuery query, CancellationToken cancellationToken)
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

        var periods = db.DepartmentMemberships.AsNoTracking().Where(m => m.DepartmentId == query.Id);
        if (!query.IncludeFormer)
        {
            periods = periods.Where(m => m.ToAt == null);
        }

        var total = await periods.CountAsync(cancellationToken);

        // The current members first, then by name.
        var items = await (
                from m in periods
                join u in db.Users on m.UserId equals u.Id
                orderby m.ToAt != null, u.Name, m.FromAt descending, m.Id
                select new DepartmentMemberResponse(u.Id, u.Name, u.Title, u.IsActive, m.FromAt, m.ToAt))
            .Skip(query.Page.Skip)
            .Take(query.Page.Take)
            .ToListAsync(cancellationToken);

        return new PagedList<DepartmentMemberResponse>(items, Math.Max(query.Page.Page, 1), query.Page.Take, total);
    }
}
