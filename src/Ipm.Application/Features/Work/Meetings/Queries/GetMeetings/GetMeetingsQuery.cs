using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Work.Meetings.Common;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.Meetings.Queries.GetMeetings;

/// <summary>
/// Spec 16 R3: the meetings the caller may see, nearest first (the coming ones from the soonest, then the past ones from the latest).
/// <paramref name="From"/> and <paramref name="To"/> are calendar days (both included) in the organization time zone, applied to the start.
/// </summary>
public sealed record GetMeetingsQuery(Guid? ProjectId, MeetingState? State, DateOnly? From, DateOnly? To, PageRequest Page)
    : IQuery<PagedList<MeetingSummaryResponse>>;
