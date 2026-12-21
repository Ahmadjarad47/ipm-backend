using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.WorkItemAttachments.Common;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;

namespace Ipm.Application.Features.Work.WorkItemAttachments.Queries.GetWorkItemAttachments;

internal sealed class GetWorkItemAttachmentsQueryHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetWorkItemAttachmentsQuery, IReadOnlyList<WorkItemAttachmentResponse>>
{
    public async ValueTask<Result<IReadOnlyList<WorkItemAttachmentResponse>>> Handle(GetWorkItemAttachmentsQuery query, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, query.WorkItemId, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        return Result.Success(await WorkItemAttachmentList.LoadAsync(db, query.WorkItemId, null, cancellationToken));
    }
}
