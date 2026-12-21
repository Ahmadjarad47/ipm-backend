using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Application.Features.Work.History.Common;
using Ipm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.History.Queries.GetProjectHistory;

internal sealed class GetProjectHistoryQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetProjectHistoryQuery, IReadOnlyList<HistoryEntryResponse>>
{
    public async ValueTask<Result<IReadOnlyList<HistoryEntryResponse>>> Handle(GetProjectHistoryQuery query, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ReadAsync(db, currentUser, access, securityLog, query.ProjectId, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var rows = await db.ProjectHistory.AsNoTracking()
            .Where(h => h.ProjectId == query.ProjectId)
            .OrderByDescending(h => h.At).ThenByDescending(h => h.JournalVersion)
            .Select(h => new { h.Id, h.JournalVersion, h.At, h.ActorId, Name = db.Users.Where(u => u.Id == h.ActorId).Select(u => u.Name).FirstOrDefault(), h.Changes })
            .ToListAsync(cancellationToken);
        return rows.Select(r => new HistoryEntryResponse(r.Id, r.JournalVersion, r.At, r.ActorId, r.Name ?? string.Empty, r.Changes)).ToList();
    }
}
