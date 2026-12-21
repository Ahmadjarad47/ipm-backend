using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Common;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.Meetings.Commands.CreateMeeting;

internal sealed class CreateMeetingCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<CreateMeetingCommand, MeetingResponse>
{
    public async ValueTask<Result<MeetingResponse>> Handle(CreateMeetingCommand command, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ReadWithAsync(db, currentUser, access, securityLog, command.ProjectId, Permissions.MeetingsManage, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (project, caller) = (guarded.Value.Project, guarded.Value.Caller);
        var editable = project.EnsureEditable(); // R1
        if (editable.IsFailure)
        {
            return editable.Error;
        }

        var created = Meeting.Create(project.Id, command.Title, command.Location, command.StartsAt, command.DurationMinutes, caller.UserId);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var participants = command.ParticipantIds ?? [];
        var valid = await MeetingChecks.EnsureParticipantsAsync(db, access, project, participants, cancellationToken); // R2
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        var set = created.Value.SetParticipants([.. participants.Select(u => new ParticipantSpec(u, Invited: true))]);
        if (set.IsFailure)
        {
            return set.Error;
        }

        db.Meetings.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await MeetingReader.DetailAsync(db, created.Value.Id, caller, cancellationToken);
    }
}
