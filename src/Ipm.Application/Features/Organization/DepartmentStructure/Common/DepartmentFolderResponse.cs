namespace Ipm.Application.Features.Organization.DepartmentStructure.Common;

/// <summary>One folder as created or renamed. <see cref="Version"/> is sent as the ETag.</summary>
public sealed record DepartmentFolderResponse(
    Guid Id,
    Guid DepartmentId,
    Guid? ParentId,
    string Name,
    uint Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
