using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Organization.Departments.Common;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentArchive;

/// <summary>
/// Every work item ever assigned to someone while they were in the department (spec 12 R8), as far as the caller may see it (R13).
/// <paramref name="Search"/> matches the ref or the title. <paramref name="Sort"/> is <c>createdAt</c>, <c>ref</c>, <c>title</c>,
/// <c>dueDate</c>, <c>completedAt</c> or <c>status</c>; without it the newest items come first.
/// </summary>
public sealed record GetDepartmentArchiveQuery(
    Guid Id,
    DepartmentWorkFilter Filter,
    string? Search,
    bool IncludeArchived,
    string? Sort,
    bool Descending,
    PageRequest Page) : IQuery<PagedList<DepartmentArchiveRow>>;
