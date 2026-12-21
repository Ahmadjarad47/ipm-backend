using Ipm.Domain.Projects;

namespace Ipm.Application.Features.Projects.Versions.Common;

/// <summary>Spec 14.8: one version with its progress (R18). <see cref="Version"/> is the ETag of the row.</summary>
public sealed record VersionResponse(
    Guid Id,
    Guid ProjectId,
    string Name,
    string Description,
    DateOnly? StartDate,
    DateOnly? DueDate,
    VersionStatus Status,
    int WorkItemCount,
    int DoneCount,
    int? Percent,
    uint Version);
