using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentById;

internal sealed class GetDepartmentByIdQueryHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetDepartmentByIdQuery, DepartmentResponse>
{
    public async ValueTask<Result<DepartmentResponse>> Handle(GetDepartmentByIdQuery query, CancellationToken cancellationToken)
    {
        var caller = await DepartmentAccess.RequireViewAsync(
            db, currentUser, access, securityLog, query.Id, cancellationToken, managersToo: true);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var department = await db.Departments.AsNoTracking().SingleOrDefaultAsync(d => d.Id == query.Id, cancellationToken);
        return department is null
            ? DepartmentErrors.NotFound
            : department.ToResponse(await DepartmentRules.ActiveMemberCountAsync(db, department.Id, cancellationToken));
    }
}
