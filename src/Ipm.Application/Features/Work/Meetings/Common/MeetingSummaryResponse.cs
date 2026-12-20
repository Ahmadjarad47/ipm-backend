using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>Spec 16.1: a meeting in a list. <see cref="Version"/> is the ETag.</summary>
public sealed record MeetingSummaryResponse(
    Guid Id, Guid ProjectId, string ProjectCode, string Title, string Location, DateTimeOffset StartsAt, int DurationMinutes, MeetingState State,
    Guid AuthorId, string AuthorName, int ParticipantCount, int AgendaCount, bool IsInvited, uint Version);
