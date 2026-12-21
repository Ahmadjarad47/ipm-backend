namespace Ipm.Domain.Work;

/// <summary>Spec 16 R2: one wanted participant of a meeting. <paramref name="Attended"/> null means attendance was not taken.</summary>
public sealed record ParticipantSpec(Guid UserId, bool Invited, bool? Attended = null);
