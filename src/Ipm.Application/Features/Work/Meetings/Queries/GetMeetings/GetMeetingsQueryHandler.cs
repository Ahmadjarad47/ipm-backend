using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Meetings.Queries.GetMeetings;

internal sealed class GetMeetingsQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access, TimeProvider time)
    : IQueryHandler<GetMeetingsQuery, PagedList<MeetingSummaryResponse>>
{
    public async ValueTask<Result<PagedList<MeetingSummaryResponse>>> Handle(GetMeetingsQuery query, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(currentUser, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var meetings = db.Meetings.AsNoTracking().VisibleTo(caller.Value); // R3
        if (query.ProjectId is { } projectId) { meetings = meetings.Where(m => m.ProjectId == projectId); }
        if (query.State is { } state) { meetings = meetings.Where(m => m.State == state); }
        if (query.From is { } fromDay) { var from = RiyadhClock.StartOfDay(fromDay); meetings = meetings.Where(m => m.StartsAt >= from); }
        if (query.To is { } toDay) { var to = RiyadhClock.EndOfDay(toDay); meetings = meetings.Where(m => m.StartsAt < to); }

        var total = await meetings.CountAsync(cancellationToken);
        var now = time.GetUtcNow();
        var page = meetings
            .OrderBy(m => m.StartsAt < now)
            .ThenBy(m => m.StartsAt < now ? (DateTimeOffset?)null : m.StartsAt)
            .ThenByDescending(m => m.StartsAt)
            .ThenBy(m => m.Id)
            .Skip(query.Page.Skip)
            .Take(query.Page.Take);
        var items = await MeetingReader.SummariesAsync(db, page, caller.Value.UserId, cancellationToken);
        return new PagedList<MeetingSummaryResponse>(items, Math.Max(query.Page.Page, 1), query.Page.Take, total);
    }
}
