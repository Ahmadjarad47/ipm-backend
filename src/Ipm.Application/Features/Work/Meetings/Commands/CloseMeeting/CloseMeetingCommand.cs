using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.CloseMeeting;

/// <summary>Spec 16 R5 (meetings.manage, If-Match).</summary>
public sealed record CloseMeetingCommand(Guid Id, uint ExpectedVersion) : ICommand<MeetingResponse>;
