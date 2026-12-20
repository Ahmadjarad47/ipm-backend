using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.ReorderAgenda;

/// <summary>Spec 16 R4: the new order as the full list of item ids (meetings.manage, If-Match on the meeting).</summary>
public sealed record ReorderAgendaCommand(Guid MeetingId, IReadOnlyList<Guid> Ids, uint ExpectedVersion) : ICommand<MeetingResponse>;
