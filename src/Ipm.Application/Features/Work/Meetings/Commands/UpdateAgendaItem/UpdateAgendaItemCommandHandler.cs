using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.Meetings.Commands.UpdateAgendaItem;

internal sealed class UpdateAgendaItemCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<UpdateAgendaItemCommand, MeetingResponse>
{
    public async ValueTask<Result<MeetingResponse>> Handle(UpdateAgendaItemCommand command, CancellationToken cancellationToken)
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

        var current = meeting.Agenda.FirstOrDefault(a => a.Id == command.ItemId);
        if (current is null)
        {
            return MeetingErrors.AgendaItemNotFound;
        }

        var spec = await MeetingChecks.EnsureAgendaItemAsync(db, caller, meeting, project, command.Item, current, cancellationToken); // R4
        if (spec.IsFailure)
        {
            return spec.Error;
        }

        var updated = meeting.UpdateAgendaItem(current.Id, spec.Value); // R5
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await MeetingReader.DetailAsync(db, meeting.Id, caller, cancellationToken);
    }
}
