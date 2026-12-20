using Ipm.Domain.Common;

namespace Ipm.Domain.Activity.Events;

/// <summary>Spec 16 R12: someone was made the accountable of a work item (also raised when it is created with one).</summary>
public sealed record WorkItemAccountableChanged(Guid WorkItemId, Guid ProjectId, string Ref, string Title, Guid AccountableId) : DomainEvent;
