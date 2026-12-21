using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common;
using Ipm.Application.Features.Work.TimeEntries.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.TimeEntries.Commands.UpdateTimeEntry;

internal sealed class UpdateTimeEntryCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : ICommandHandler<UpdateTimeEntryCommand, TimeEntryResponse>
{
    public async ValueTask<Result<TimeEntryResponse>> Handle(UpdateTimeEntryCommand command, CancellationToken cancellationToken)
    {
        var loaded = await TimeEntryGuard.LoadAsync(db, currentUser, access, securityLog, command.Id, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var (entry, guarded) = loaded.Value;
        var may = await TimeEntryGuard.EnsureMayWriteAsync(guarded.Caller, guarded.Project, entry.UserId, securityLog, cancellationToken); // R3
        if (may.IsFailure)
        {
            return may.Error;
        }

        if (!entry.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (guarded.Project.IsArchived)
        {
            return WorkItemErrors.ProjectArchived;
        }

        var activity = await TimeEntryGuard.EnsureActivityAsync(db, command.ActivityId, entry.ActivityId, cancellationToken);
        if (activity.IsFailure)
        {
            return activity.Error;
        }

        // R3: giving the entry to someone else needs time.manage, and that person must be a member.
        if (command.UserId is { } newOwner && newOwner != entry.UserId)
        {
            var reassign = await TimeEntryGuard.EnsureMayWriteAsync(guarded.Caller, guarded.Project, newOwner, securityLog, cancellationToken);
            if (reassign.IsFailure)
            {
                return reassign.Error;
            }

            entry.ChangeUser(newOwner);
        }

        var updated = entry.Update(command.SpentOn, command.Hours, command.ActivityId, command.Comment, RiyadhClock.Today(time));
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await TimeEntryReader.ToResponsesAsync(db, db.TimeEntries.Where(e => e.Id == entry.Id), cancellationToken)).Single();
    }
}
