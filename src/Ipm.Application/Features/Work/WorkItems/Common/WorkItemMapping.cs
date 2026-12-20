using Ipm.Domain.Config;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.WorkItems.Common;

internal static class WorkItemMapping
{
    /// <summary>The item as a response; <paramref name="workingDays"/> (spec 16 R13) gives <see cref="WorkItemResponse.DurationDays"/>.</summary>
    public static WorkItemResponse ToResponse(this WorkItem item, IReadOnlyCollection<int> workingDays) => new(
        item.Id,
        item.Ref,
        item.ProjectId,
        item.TypeId,
        item.Title,
        item.Description,
        item.StatusId,
        item.Priority,
        item.AssigneeIds,
        item.StartDate,
        item.DueDate,
        item.ParentId,
        item.Fields,
        item.IsArchived,
        item.CreatedBy,
        item.CreatedAt,
        item.CompletedAt,
        item.Version,
        AccountableId: item.AccountableId,
        VersionId: item.VersionId,
        EstimateHours: item.EstimateHours,
        RemainingHours: item.RemainingHours,
        ProgressPercent: item.ProgressPercent,
        DurationDays: WorkCalendar.Count(item.StartDate, item.DueDate, workingDays));
}
