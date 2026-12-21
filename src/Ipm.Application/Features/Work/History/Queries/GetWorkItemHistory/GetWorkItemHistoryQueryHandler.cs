using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.History.Common;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.History.Queries.GetWorkItemHistory;

internal sealed class GetWorkItemHistoryQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetWorkItemHistoryQuery, IReadOnlyList<HistoryEntryResponse>>
{
    public async ValueTask<Result<IReadOnlyList<HistoryEntryResponse>>> Handle(GetWorkItemHistoryQuery query, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, query.WorkItemId, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var rows = await db.WorkItemHistory.AsNoTracking()
            .Where(h => h.WorkItemId == query.WorkItemId)
            .OrderByDescending(h => h.At).ThenByDescending(h => h.JournalVersion)
            .Select(h => new { h.Id, h.JournalVersion, h.At, h.ActorId, Name = db.Users.Where(u => u.Id == h.ActorId).Select(u => u.Name).FirstOrDefault(), h.Changes })
            .ToListAsync(cancellationToken);
        return rows.Select(r => new HistoryEntryResponse(r.Id, r.JournalVersion, r.At, r.ActorId, r.Name ?? string.Empty, r.Changes)).ToList();
    }
}
