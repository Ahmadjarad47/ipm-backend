using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.DeleteAgendaItem;

internal sealed class DeleteAgendaItemCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<DeleteAgendaItemCommand, MeetingResponse>
{
    public async ValueTask<Result<MeetingResponse>> Handle(DeleteAgendaItemCommand command, CancellationToken cancellationToken)
    {
        var guarded = await MeetingGuard.ChangeAsync(db, currentUser, access, securityLog, command.MeetingId, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (meeting, _, caller) = guarded.Value;
        if (!meeting.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var removed = meeting.RemoveAgendaItem(command.ItemId); // R4, R5
        if (removed.IsFailure)
        {
            return removed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await MeetingReader.DetailAsync(db, meeting.Id, caller, cancellationToken);
    }
}
