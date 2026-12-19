namespace Ipm.Api.Endpoints.Work.WorkItems.SetWorkItemPlanning;

public sealed record SetWorkItemPlanningRequest(
    Guid? AccountableId, Guid? VersionId, decimal? EstimateHours, decimal? RemainingHours, int? ProgressPercent);
