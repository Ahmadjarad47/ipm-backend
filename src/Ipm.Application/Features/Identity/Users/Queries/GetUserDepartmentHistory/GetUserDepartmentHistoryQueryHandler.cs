using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Identity.Users.Queries.GetUserDepartmentHistory;

internal sealed class GetUserDepartmentHistoryQueryHandler(IApplicationDbContext db)
    : IQueryHandler<GetUserDepartmentHistoryQuery, IReadOnlyList<UserDepartmentPeriod>>
{
    public async ValueTask<Result<IReadOnlyList<UserDepartmentPeriod>>> Handle(
        GetUserDepartmentHistoryQuery query, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == query.Id, cancellationToken))
        {
            return UserErrors.NotFound;
        }

        IReadOnlyList<UserDepartmentPeriod> periods = await (
                from m in db.DepartmentMemberships.AsNoTracking()
                join d in db.Departments on m.DepartmentId equals d.Id
                where m.UserId == query.Id
                orderby m.FromAt descending, m.Id descending
                select new UserDepartmentPeriod(m.DepartmentId, d.Name, m.FromAt, m.ToAt, m.ChangedBy))
            .ToListAsync(cancellationToken);

        return Result.Success(periods);
    }
}
