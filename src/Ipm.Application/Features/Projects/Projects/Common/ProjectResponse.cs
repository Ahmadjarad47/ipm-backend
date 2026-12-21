using System.Text.Json;
using Ipm.Domain.Projects;

namespace Ipm.Application.Features.Projects.Projects.Common;

/// <summary>
/// One project. <see cref="Version"/> is sent as the ETag and moves with every change of the project, its members included.
/// <see cref="WorkflowOverrides"/> maps a work item type to the workflow this project uses for it instead of the type own.
/// Spec 14: <see cref="ParentName"/> is null when the parent is not visible to the caller; <see cref="Children"/> lists the visible
/// sub-projects; <see cref="Fields"/> holds the project field values; <see cref="Health"/> is how the project is going. Spec 16 R10:
/// <see cref="IsFavorite"/> is whether the caller starred it (filled by the list and the single read).
/// </summary>
public sealed record ProjectResponse(
    Guid Id,
    string Code,
    string Name,
    string Description,
    Guid OwnerId,
    Guid StatusId,
    DateOnly StartDate,
    DateOnly EndDate,
    bool Archived,
    IReadOnlyList<ProjectMemberResponse> Members,
    IReadOnlyList<Guid> AllowedTypeIds,
    Guid DefaultTypeId,
    IReadOnlyDictionary<Guid, Guid> WorkflowOverrides,
    uint Version,
    ProjectProgress? Progress = null,
    int WorkItemCount = 0,
    int OverdueCount = 0,
    string? RefPattern = null,
    IReadOnlyList<Ipm.Application.Features.Git.Repositories.Common.RepositoryResponse>? Repositories = null,
    Guid? ParentId = null,
    string? ParentName = null,
    IReadOnlyList<ProjectChildResponse>? Children = null,
    int ChildCount = 0,
    IReadOnlyDictionary<string, JsonElement>? Fields = null,
    ProjectHealth? Health = null,
    string HealthNote = "",
    DateTimeOffset? HealthUpdatedAt = null,
    Guid? HealthUpdatedBy = null,
    IReadOnlyList<ProjectDepartmentResponse>? Departments = null,
    bool IsFavorite = false);
