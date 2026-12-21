using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.AddAgendaItem;

/// <summary>Spec 16 R4, R5: a new item at the end of the agenda (meetings.manage, If-Match on the meeting).</summary>
public sealed record AddAgendaItemCommand(Guid MeetingId, AgendaItemInput Item, uint ExpectedVersion) : ICommand<MeetingResponse>;
