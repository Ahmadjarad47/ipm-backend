using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.UpdateMeeting;

internal sealed class UpdateMeetingCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<UpdateMeetingCommand, MeetingResponse>
{
    public async ValueTask<Result<MeetingResponse>> Handle(UpdateMeetingCommand command, CancellationToken cancellationToken)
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

        var updated = meeting.Update(command.Title, command.Location, command.StartsAt, command.DurationMinutes);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await MeetingReader.DetailAsync(db, meeting.Id, caller, cancellationToken);
    }
}
