using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.WorkItems.Queries.GetWorkItemAssignments;

internal sealed class GetWorkItemAssignmentsQueryHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetWorkItemAssignmentsQuery, IReadOnlyList<WorkItemAssignmentResponse>>
{
    public async ValueTask<Result<IReadOnlyList<WorkItemAssignmentResponse>>> Handle(
        GetWorkItemAssignmentsQuery query, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, query.Id, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        IReadOnlyList<WorkItemAssignmentResponse> items = await db.WorkItemAssignments
            .AsNoTracking()
            .Where(a => a.WorkItemId == query.Id)
            .OrderByDescending(a => a.AssignedAt).ThenByDescending(a => a.Id)
            .Select(a => new WorkItemAssignmentResponse(
                a.Id, a.UserId, a.DepartmentId, a.AssignedAt, a.AssignedBy, a.UnassignedAt, a.UnassignedBy))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
