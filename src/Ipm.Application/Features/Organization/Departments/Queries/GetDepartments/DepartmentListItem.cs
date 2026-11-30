namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartments;

public sealed record DepartmentListItem(Guid Id, string Name, string Description, bool IsActive, bool IsDefault, int ActiveMemberCount);
