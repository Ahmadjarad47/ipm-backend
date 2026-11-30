using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common.Pagination;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartments;

/// <summary><paramref name="Search"/> matches the name, whatever its letter case.</summary>
public sealed record GetDepartmentsQuery(string? Search, bool? Active, PageRequest Page) : IQuery<PagedList<DepartmentListItem>>;
