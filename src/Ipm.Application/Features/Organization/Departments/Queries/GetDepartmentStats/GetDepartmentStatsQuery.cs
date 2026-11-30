using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentStats;

/// <summary>The counts of the work currently assigned to the department (spec 12 R9, R11), as far as the caller may see it (R13).</summary>
public sealed record GetDepartmentStatsQuery(Guid Id, DepartmentWorkFilter Filter) : IQuery<DepartmentStatsResponse>;
