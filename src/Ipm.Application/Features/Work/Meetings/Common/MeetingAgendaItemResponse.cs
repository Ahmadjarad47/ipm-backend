namespace Ipm.Application.Features.Work.Meetings.Common;

/// <summary>Spec 16.1: one agenda item. The work item ref and title are only filled for those who may see the work of the project.</summary>
public sealed record MeetingAgendaItemResponse(
    Guid Id, string Title, string Notes, int? DurationMinutes, Guid? PresenterId, string? PresenterName, Guid? WorkItemId, string? WorkItemRef,
    string? WorkItemTitle, int Position, bool InBacklog, string Outcome);
