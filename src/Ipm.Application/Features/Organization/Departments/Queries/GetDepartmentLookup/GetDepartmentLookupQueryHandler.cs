using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentLookup;

internal sealed class GetDepartmentLookupQueryHandler(IApplicationDbContext db)
    : IQueryHandler<GetDepartmentLookupQuery, IReadOnlyList<DepartmentLookupItem>>
{
    public async ValueTask<Result<IReadOnlyList<DepartmentLookupItem>>> Handle(
        GetDepartmentLookupQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<DepartmentLookupItem> items = await db.Departments
            .AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentLookupItem(d.Id, d.Name, d.IsActive, d.IsDefault))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
