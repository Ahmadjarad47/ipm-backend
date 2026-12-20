using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Common;

namespace Ipm.Application.Features.Work.Meetings.Queries.GetMeetingById;

internal sealed class GetMeetingByIdQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetMeetingByIdQuery, MeetingResponse>
{
    public async ValueTask<Result<MeetingResponse>> Handle(GetMeetingByIdQuery query, CancellationToken cancellationToken)
    {
        var guarded = await MeetingGuard.ReadAsync(db, currentUser, access, securityLog, query.Id, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        return await MeetingReader.DetailAsync(db, query.Id, guarded.Value.Caller, cancellationToken);
    }
}
