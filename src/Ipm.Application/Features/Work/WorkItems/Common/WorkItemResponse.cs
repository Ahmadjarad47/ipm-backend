using System.Text.Json;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>
/// One work item. <see cref="Version"/> is sent as the ETag and moves with every change of the item. <see cref="CompletedAt"/> is when it
/// reached a done status (spec 12 R10). <see cref="DurationDays"/> is the working days from the start to the due date (spec 16 R13).
/// </summary>
public sealed record WorkItemResponse(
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
    DevIndicator? Dev = null,
    Guid? AccountableId = null,
    Guid? VersionId = null,
    decimal? EstimateHours = null,
    decimal? RemainingHours = null,
    int? ProgressPercent = null,
    WorkItemTotals? Totals = null,
    int WatcherCount = 0,
    bool IsWatching = false,
    int AttachmentCount = 0,
    decimal SpentHours = 0,
    IReadOnlyList<Guid>? AllowedToStatusIds = null,
    int? DurationDays = null);
