using System.Text.Json;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Work;

namespace Ipm.Api.Endpoints.Work.WorkItems.CreateWorkItem;

public sealed record CreateWorkItemRequest(
    Guid ProjectId,
    Guid TypeId,
    string Title,
    string? Description,
    Priority? Priority,
    DateOnly? StartDate,
    DateOnly? DueDate,
    IReadOnlyList<Guid>? AssigneeIds,
    Guid? ParentId,
    Dictionary<string, JsonElement>? Fields,
    IReadOnlyList<AssigneeDepartment>? AssigneeDepartments = null,
    Guid? AccountableId = null,
    Guid? VersionId = null,
    decimal? EstimateHours = null,
    decimal? RemainingHours = null,
    int? ProgressPercent = null);
