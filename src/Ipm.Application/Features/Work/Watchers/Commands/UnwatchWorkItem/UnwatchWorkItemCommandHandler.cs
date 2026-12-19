using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Watchers.Commands.UnwatchWorkItem;

internal sealed class UnwatchWorkItemCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<UnwatchWorkItemCommand>
{
    public async ValueTask<Result> Handle(UnwatchWorkItemCommand command, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, command.WorkItemId, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var me = guarded.Value.Caller.UserId;
        var row = await db.WorkItemWatchers.SingleOrDefaultAsync(w => w.WorkItemId == command.WorkItemId && w.UserId == me, cancellationToken);
        if (row is not null)
        {
            db.WorkItemWatchers.Remove(row);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
