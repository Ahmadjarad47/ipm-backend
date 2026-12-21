using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Work.Meetings.Commands.DeleteMeeting;

/// <summary>Spec 16 R1 (meetings.manage, If-Match): removes the meeting with its participants and agenda; the audit log keeps the trace.</summary>
public sealed record DeleteMeetingCommand(Guid Id, uint ExpectedVersion) : ICommand;
