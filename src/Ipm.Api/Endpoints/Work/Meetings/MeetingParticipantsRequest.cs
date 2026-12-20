using Ipm.Application.Features.Work.Meetings.Common;

namespace Ipm.Api.Endpoints.Work.Meetings;

/// <summary>Spec 16 R2: the whole participant list.</summary>
public sealed record MeetingParticipantsRequest(IReadOnlyList<ParticipantInput>? Participants);
