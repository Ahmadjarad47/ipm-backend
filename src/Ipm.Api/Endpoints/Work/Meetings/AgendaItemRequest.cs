namespace Ipm.Api.Endpoints.Work.Meetings;

/// <summary>Spec 16 R4: an agenda item; a title or a work item (or both). <c>outcome</c> is only read on update (null keeps it).</summary>
public sealed record AgendaItemRequest(
    string? Title, string? Notes, int? DurationMinutes, Guid? PresenterId, Guid? WorkItemId, bool? InBacklog, string? Outcome);
