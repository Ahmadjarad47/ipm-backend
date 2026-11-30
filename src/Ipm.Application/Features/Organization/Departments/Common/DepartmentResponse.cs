namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>One department. <see cref="Version"/> is sent as the ETag.</summary>
public sealed record DepartmentResponse(
    Guid Id,
    string Name,
    string Description,
    bool IsActive,
    bool IsDefault,
    int ActiveMemberCount,
    uint Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
