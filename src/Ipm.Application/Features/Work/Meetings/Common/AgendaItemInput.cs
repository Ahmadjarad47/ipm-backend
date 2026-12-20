namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>Spec 16 R4: the values of an agenda item as a client sends them. <see cref="Outcome"/> null keeps the current one.</summary>
public sealed record AgendaItemInput(
    string? Title, string? Notes, int? DurationMinutes, Guid? PresenterId, Guid? WorkItemId, bool? InBacklog, string? Outcome = null);
