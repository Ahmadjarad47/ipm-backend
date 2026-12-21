using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Watchers.Commands.WatchWorkItem;

internal sealed class WatchWorkItemCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : ICommandHandler<WatchWorkItemCommand>
{
    public async ValueTask<Result> Handle(WatchWorkItemCommand command, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, command.WorkItemId, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var me = guarded.Value.Caller.UserId;
        if (!await db.WorkItemWatchers.AnyAsync(w => w.WorkItemId == command.WorkItemId && w.UserId == me, cancellationToken))
        {
            db.WorkItemWatchers.Add(WorkItemWatcher.Create(command.WorkItemId, me, time.GetUtcNow(), me));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
