using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.DeleteAgendaItem;

/// <summary>Spec 16 R4, R5 (meetings.manage, If-Match on the meeting).</summary>
public sealed record DeleteAgendaItemCommand(Guid MeetingId, Guid ItemId, uint ExpectedVersion) : ICommand<MeetingResponse>;
