using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.UpdateMeeting;

/// <summary>Spec 16 R1, R5 (meetings.manage, If-Match). A closed meeting is refused.</summary>
public sealed record UpdateMeetingCommand(Guid Id, string Title, string? Location, DateTimeOffset StartsAt, int DurationMinutes, uint ExpectedVersion)
    : ICommand<MeetingResponse>;
