namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>Spec 14 R10, R13, R14, R17: who is accountable, which version, the hours and the progress of a work item.</summary>
public sealed record WorkItemPlanning(
    Guid? AccountableId, Guid? VersionId, decimal? EstimateHours, decimal? RemainingHours, int? ProgressPercent);
