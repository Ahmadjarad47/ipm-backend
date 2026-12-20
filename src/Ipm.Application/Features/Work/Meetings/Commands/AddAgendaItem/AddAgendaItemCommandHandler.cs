using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.AddAgendaItem;

internal sealed class AddAgendaItemCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<AddAgendaItemCommand, MeetingResponse>
{
    public async ValueTask<Result<MeetingResponse>> Handle(AddAgendaItemCommand command, CancellationToken cancellationToken)
    {
        var guarded = await MeetingGuard.ChangeAsync(db, currentUser, access, securityLog, command.MeetingId, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (meeting, project, caller) = guarded.Value;
        if (!meeting.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var spec = await MeetingChecks.EnsureAgendaItemAsync(db, caller, meeting, project, command.Item, null, cancellationToken); // R4
        if (spec.IsFailure)
        {
            return spec.Error;
        }

        var added = meeting.AddAgendaItem(spec.Value);
        if (added.IsFailure)
        {
            return added.Error;
        }

        db.MeetingAgendaItems.Add(added.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await MeetingReader.DetailAsync(db, meeting.Id, caller, cancellationToken);
    }
}
