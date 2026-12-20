using Ipm.Domain.Common;

namespace Ipm.Domain.Activity.Events;

/// <summary>Spec 16 R2: people were newly invited to a meeting (also raised when it is created with participants).</summary>
public sealed record MeetingInvited(Guid MeetingId, Guid ProjectId, string Title, DateTimeOffset StartsAt, IReadOnlyList<Guid> Invited) : DomainEvent;
