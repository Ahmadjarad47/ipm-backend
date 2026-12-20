using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.Meetings.Commands.SetMeetingParticipants;

internal sealed class SetMeetingParticipantsCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<SetMeetingParticipantsCommand, MeetingResponse>
{
    public async ValueTask<Result<MeetingResponse>> Handle(SetMeetingParticipantsCommand command, CancellationToken cancellationToken)
    {
        var guarded = await MeetingGuard.ChangeAsync(db, currentUser, access, securityLog, command.Id, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (meeting, project, caller) = guarded.Value;
        if (!meeting.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        // R2: only people who are new to the meeting are checked again (someone already in it may have left the project since).
        var newcomers = command.Participants.Select(p => p.UserId).Where(u => meeting.Participants.All(p => p.UserId != u)).ToList();
        var valid = await MeetingChecks.EnsureParticipantsAsync(db, access, project, newcomers, cancellationToken);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        var set = meeting.SetParticipants([.. command.Participants.Select(p => new ParticipantSpec(p.UserId, p.Invited, p.Attended))]);
        if (set.IsFailure)
        {
            return set.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await MeetingReader.DetailAsync(db, meeting.Id, caller, cancellationToken);
    }
}
