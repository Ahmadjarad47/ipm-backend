namespace Ipm.Domain.Work;

/// <summary>Spec 16 R4: the values of one agenda item. The work item and the presenter were checked by the handler.</summary>
public sealed record AgendaItemSpec(
    string? Title, string? Notes, int? DurationMinutes, Guid? PresenterId, Guid? WorkItemId, bool InBacklog, string? Outcome = null);
