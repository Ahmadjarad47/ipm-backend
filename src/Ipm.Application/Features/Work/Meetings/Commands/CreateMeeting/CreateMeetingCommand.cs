using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.CreateMeeting;

/// <summary>Spec 16 R1, R2: a new meeting in a project (meetings.manage); everyone in <paramref name="ParticipantIds"/> is invited and told.</summary>
public sealed record CreateMeetingCommand(
    Guid ProjectId, string Title, string? Location, DateTimeOffset StartsAt, int DurationMinutes, IReadOnlyList<Guid>? ParticipantIds) : ICommand<MeetingResponse>;
