namespace Ipm.Api.Endpoints.Work.Meetings;

/// <summary>Spec 16 R1, R2: the body of create and update. <c>participantIds</c> is only read on create (everyone in it is invited).</summary>
public sealed record MeetingRequest(string Title, string? Location, DateTimeOffset StartsAt, int DurationMinutes, IReadOnlyList<Guid>? ParticipantIds);
