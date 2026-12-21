using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;

namespace Ipm.Application.Features.Work.Meetings.Queries.GetMeetingById;

/// <summary>Spec 16 R3: a meeting the caller may see, with participants and agenda; any other is a 404.</summary>
public sealed record GetMeetingByIdQuery(Guid Id) : IQuery<MeetingResponse>;
