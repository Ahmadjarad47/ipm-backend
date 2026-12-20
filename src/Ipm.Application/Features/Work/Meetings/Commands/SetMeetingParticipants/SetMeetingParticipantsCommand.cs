using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Meetings.Common;

namespace Ipm.Application.Features.Work.Meetings.Commands.SetMeetingParticipants;

/// <summary>Spec 16 R2, R5: replaces the whole participant list (meetings.manage, If-Match). A closed meeting only takes attendance.</summary>
public sealed record SetMeetingParticipantsCommand(Guid Id, IReadOnlyList<ParticipantInput> Participants, uint ExpectedVersion) : ICommand<MeetingResponse>;
