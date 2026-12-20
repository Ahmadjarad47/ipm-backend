using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.TimeEntries.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.TimeEntries.Commands.DeleteTimeEntry;

internal sealed class DeleteTimeEntryCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<DeleteTimeEntryCommand>
{
    public async ValueTask<Result> Handle(DeleteTimeEntryCommand command, CancellationToken cancellationToken)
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

        db.TimeEntries.Remove(entry); // spec 15 §8.3: deleted for real, the audit log keeps the trace
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
