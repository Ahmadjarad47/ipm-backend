using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.UpdateAgendaItem;

/// <summary>Spec 16 R4, R5: changes one agenda item (meetings.manage, If-Match on the meeting). A closed meeting only takes the outcome.</summary>
public sealed record UpdateAgendaItemCommand(Guid MeetingId, Guid ItemId, AgendaItemInput Item, uint ExpectedVersion) : ICommand<MeetingResponse>;
