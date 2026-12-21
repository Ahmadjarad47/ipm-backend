namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>Spec 16 R2: one participant as a client sends it.</summary>
public sealed record ParticipantInput(Guid UserId, bool Invited, bool? Attended);
