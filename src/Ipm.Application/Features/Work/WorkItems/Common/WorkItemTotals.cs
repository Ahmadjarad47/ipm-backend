namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>Spec 14 R15: what all the descendants of a parent add up to.</summary>
public sealed record WorkItemTotals(decimal? EstimateHours, decimal? RemainingHours, int? ProgressPercent, decimal? SpentHours = null);
