using System.Text.Json;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Config;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.MyTasks.Queries.GetMyTasks;

/// <summary>
/// A work item as <see cref="WorkItemResponse"/> shows it, plus its project, the category of its status and, for open tasks, the due-date
/// <paramref name="Bucket"/>: <c>overdue</c>, <c>today</c>, <c>week</c>, <c>later</c> or <c>none</c> (null for done tasks).
/// </summary>
public sealed record MyTaskItem(
    Guid Id,
    string Ref,
    Guid ProjectId,
    Guid TypeId,
    string Title,
    string Description,
    Guid StatusId,
    Priority Priority,
    IReadOnlyList<Guid> AssigneeIds,
    DateOnly? StartDate,
    DateOnly? DueDate,
    Guid? ParentId,
    IReadOnlyDictionary<string, JsonElement> Fields,
    bool Archived,
    Guid? CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    uint Version,
    DevIndicator? Dev,
    string ProjectCode,
    string ProjectName,
    StatusCategory StatusCategory,
    string? Bucket)
{
    internal static MyTaskItem From(WorkItemResponse i, string projectCode, string projectName, StatusCategory category, string? bucket) => new(
        i.Id, i.Ref, i.ProjectId, i.TypeId, i.Title, i.Description, i.StatusId, i.Priority, i.AssigneeIds, i.StartDate, i.DueDate, i.ParentId, i.Fields,
        i.Archived, i.CreatedBy, i.CreatedAt, i.CompletedAt, i.Version, i.Dev, projectCode, projectName, category, bucket);
}
