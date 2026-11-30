namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>
/// The dashboard of a department (spec 12 R11). <see cref="Pending"/> is not started, <see cref="InProgress"/> active and blocked;
/// <see cref="Total"/> counts every category. <see cref="ByCategory"/> has every category, zeros included.
/// </summary>
public sealed record DepartmentStatsResponse(
    int Total,
    int Pending,
    int InProgress,
    int Completed,
    int Cancelled,
    int Overdue,
    IReadOnlyDictionary<string, int> ByCategory,
    IReadOnlyList<DepartmentProjectStats> ByProject,
    IReadOnlyList<DepartmentEmployeeStats> ByEmployee);
