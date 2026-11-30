namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentMembers;

/// <summary>One period of one person in the department. <see cref="To"/> is null while they still belong to it.</summary>
public sealed record DepartmentMemberResponse(Guid UserId, string Name, string Title, bool IsActive, DateTimeOffset From, DateTimeOffset? To);
