namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>The department work one person is assigned to now. An item with several assignees counts for each of them.</summary>
public sealed record DepartmentEmployeeStats(Guid UserId, int Total, int Completed, int Overdue);
