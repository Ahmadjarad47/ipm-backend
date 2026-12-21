namespace Ipm.Domain.Projects;

/// <summary>One wanted member of a project: the user, the main role, extra roles (spec 15 R11) and the department it came from (spec 15 R9).</summary>
public sealed record MemberSpec(Guid UserId, Guid RoleId, IReadOnlyList<Guid>? ExtraRoleIds = null, Guid? ViaDepartmentId = null);
