namespace Ipm.Application.Features.Projects.Projects.Common;

/// <summary>
/// One entry of the member list of a project: a user and their project-scope role, and (spec 15 R11) extra roles. Null
/// <paramref name="ExtraRoleIds"/> keeps the extra roles the member already has (clients that do not know them change nothing).
/// </summary>
public sealed record MemberAssignment(Guid UserId, Guid RoleId, IReadOnlyList<Guid>? ExtraRoleIds = null);
