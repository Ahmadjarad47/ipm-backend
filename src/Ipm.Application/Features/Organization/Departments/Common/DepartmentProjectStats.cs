namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>The department work in one project the caller may count.</summary>
public sealed record DepartmentProjectStats(Guid ProjectId, string ProjectName, int Total, int Completed, int Overdue);
