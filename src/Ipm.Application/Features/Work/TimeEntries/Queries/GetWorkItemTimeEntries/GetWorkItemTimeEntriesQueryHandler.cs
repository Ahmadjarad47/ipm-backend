using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.TimeEntries.Common;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.TimeEntries.Queries.GetWorkItemTimeEntries;

internal sealed class GetWorkItemTimeEntriesQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetWorkItemTimeEntriesQuery, IReadOnlyList<TimeEntryResponse>>
{
    public async ValueTask<Result<IReadOnlyList<TimeEntryResponse>>> Handle(GetWorkItemTimeEntriesQuery query, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, query.WorkItemId, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var entries = db.TimeEntries.AsNoTracking().Where(e => e.WorkItemId == query.WorkItemId).VisibleTo(guarded.Value.Caller)
            .OrderByDescending(e => e.SpentOn).ThenByDescending(e => e.CreatedAt);
        return await TimeEntryReader.ToResponsesAsync(db, entries, cancellationToken);
    }
}
