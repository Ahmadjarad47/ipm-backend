using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common;
using Ipm.Application.Features.Work.TimeEntries.Common;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.TimeEntries.Commands.LogTime;

internal sealed class LogTimeCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : ICommandHandler<LogTimeCommand, TimeEntryResponse>
{
    public async ValueTask<Result<TimeEntryResponse>> Handle(LogTimeCommand command, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, command.WorkItemId, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (item, project, caller) = (guarded.Value.Item, guarded.Value.Project, guarded.Value.Caller);
        var userId = command.UserId ?? caller.UserId;
        var may = await TimeEntryGuard.EnsureMayWriteAsync(caller, project, userId, securityLog, cancellationToken);
        if (may.IsFailure)
        {
            return may.Error;
        }

        if (item.IsArchived)
        {
            return WorkItemErrors.Archived;
        }

        if (project.IsArchived)
        {
            return WorkItemErrors.ProjectArchived;
        }

        var activity = await TimeEntryGuard.EnsureActivityAsync(db, command.ActivityId, null, cancellationToken);
        if (activity.IsFailure)
        {
            return activity.Error;
        }

        var created = TimeEntry.Create(project.Id, item.Id, userId, caller.UserId, command.SpentOn, command.Hours, command.ActivityId, command.Comment, RiyadhClock.Today(time));
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.TimeEntries.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await TimeEntryReader.ToResponsesAsync(db, db.TimeEntries.Where(e => e.Id == created.Value.Id), cancellationToken)).Single();
    }
}
