using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Watchers.Common;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;

namespace Ipm.Application.Features.Work.Watchers.Queries.GetWatchers;

internal sealed class GetWatchersQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetWatchersQuery, IReadOnlyList<WatcherResponse>>
{
    public async ValueTask<Result<IReadOnlyList<WatcherResponse>>> Handle(GetWatchersQuery query, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, query.WorkItemId, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        return Result.Success(await WatcherList.LoadAsync(db, query.WorkItemId, cancellationToken));
    }
}
