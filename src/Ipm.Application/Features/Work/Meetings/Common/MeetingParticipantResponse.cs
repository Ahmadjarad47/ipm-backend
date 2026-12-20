namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>Spec 16.1: one participant of a meeting. <see cref="Attended"/> is null until attendance is taken.</summary>
public sealed record MeetingParticipantResponse(Guid UserId, string UserName, bool Invited, bool? Attended);
