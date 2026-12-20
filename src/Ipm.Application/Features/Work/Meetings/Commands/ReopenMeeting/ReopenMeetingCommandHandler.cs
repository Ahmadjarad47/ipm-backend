using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.ReopenMeeting;

internal sealed class ReopenMeetingCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<ReopenMeetingCommand, MeetingResponse>
{
    public async ValueTask<Result<MeetingResponse>> Handle(ReopenMeetingCommand command, CancellationToken cancellationToken)
    {
        var guarded = await MeetingGuard.ChangeAsync(db, currentUser, access, securityLog, command.Id, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (meeting, _, caller) = guarded.Value;
        if (!meeting.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        meeting.Reopen(); // R5
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await MeetingReader.DetailAsync(db, meeting.Id, caller, cancellationToken);
    }
}
