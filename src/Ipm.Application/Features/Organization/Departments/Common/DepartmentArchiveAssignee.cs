namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>One period someone was assigned to the item while in this department. <see cref="IsCurrent"/>: the period is still open.</summary>
public sealed record DepartmentArchiveAssignee(Guid UserId, DateTimeOffset AssignedAt, DateTimeOffset? UnassignedAt, bool IsCurrent);
