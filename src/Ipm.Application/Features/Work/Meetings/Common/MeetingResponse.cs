using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>Spec 16.1: one meeting with its participants and agenda (in order). <see cref="Version"/> is the ETag.</summary>
public sealed record MeetingResponse(
    Guid Id, Guid ProjectId, string ProjectCode, string Title, string Location, DateTimeOffset StartsAt, int DurationMinutes, MeetingState State,
    Guid AuthorId, string AuthorName, int ParticipantCount, int AgendaCount, bool IsInvited, uint Version,
    IReadOnlyList<MeetingParticipantResponse> Participants, IReadOnlyList<MeetingAgendaItemResponse> Agenda, IReadOnlyList<Guid> WatcherIds);
