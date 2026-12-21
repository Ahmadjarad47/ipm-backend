using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Watchers.Common;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Watchers.Commands.SetWatchers;

internal sealed class SetWatchersCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : ICommandHandler<SetWatchersCommand, IReadOnlyList<WatcherResponse>>
{
    public async ValueTask<Result<IReadOnlyList<WatcherResponse>>> Handle(SetWatchersCommand command, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, command.WorkItemId, Permissions.TasksEdit, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (project, caller) = (guarded.Value.Project, guarded.Value.Caller);
        var wanted = command.UserIds;
        if (wanted.Distinct().Count() != wanted.Count)
        {
            return WorkItemErrors.WatchersInvalid;
        }

        var current = await db.WorkItemWatchers.Where(w => w.WorkItemId == command.WorkItemId).ToListAsync(cancellationToken);
        var added = wanted.Where(u => current.TrueForAll(w => w.UserId != u)).ToList();

        // R11: a new watcher is an active user who can see the item (a member of its project, or someone who sees every project).
        if (added.Count > 0)
        {
            var active = await db.Users.AsNoTracking().Where(u => added.Contains(u.Id) && u.IsActive).Select(u => u.Id).ToListAsync(cancellationToken);
            var members = project.Members.Select(m => m.UserId).ToHashSet();
            var systemViewers = await db.Users.AsNoTracking()
                .Where(u => added.Contains(u.Id))
                .Where(u => db.Roles.Any(r => u.RoleIds.Contains(r.Id) && r.Granted.Contains(Permissions.TasksView) && !r.Denied.Contains(Permissions.TasksView)))
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);
            if (!added.TrueForAll(u => active.Contains(u) && (members.Contains(u) || systemViewers.Contains(u))))
            {
                return WorkItemErrors.WatchersInvalid;
            }
        }

        db.WorkItemWatchers.RemoveRange(current.Where(w => !wanted.Contains(w.UserId)));
        foreach (var userId in added)
        {
            db.WorkItemWatchers.Add(WorkItemWatcher.Create(command.WorkItemId, userId, time.GetUtcNow(), caller.UserId));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(await WatcherList.LoadAsync(db, command.WorkItemId, cancellationToken));
    }
}
