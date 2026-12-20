using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.DeleteMeeting;

internal sealed class DeleteMeetingCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<DeleteMeetingCommand>
{
    public async ValueTask<Result> Handle(DeleteMeetingCommand command, CancellationToken cancellationToken)
    {
        var guarded = await MeetingGuard.ChangeAsync(db, currentUser, access, securityLog, command.Id, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var meeting = guarded.Value.Meeting;
        if (!meeting.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        db.Meetings.Remove(meeting);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
