namespace Ipm.Application.Features.Projects.Projects.Common;

/// <summary>Spec 15 R9: a department that is a member of the project, with its role.</summary>
public sealed record ProjectDepartmentResponse(Guid DepartmentId, Guid RoleId);
