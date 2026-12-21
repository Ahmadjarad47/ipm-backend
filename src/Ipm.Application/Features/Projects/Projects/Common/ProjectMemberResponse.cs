namespace Ipm.Application.Features.Projects.Projects.Common;

/// <summary>A member of a project, their project-scope role, extra roles (spec 15 R11) and the department the membership came from (R9).</summary>
public sealed record ProjectMemberResponse(Guid UserId, Guid RoleId, IReadOnlyList<Guid>? ExtraRoleIds = null, Guid? ViaDepartmentId = null);
