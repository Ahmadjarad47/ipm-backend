using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common.Pagination;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentMembers;

/// <summary>The people of a department; with <paramref name="IncludeFormer"/>, also every period that has ended (one row per period).</summary>
public sealed record GetDepartmentMembersQuery(Guid Id, bool IncludeFormer, PageRequest Page) : IQuery<PagedList<DepartmentMemberResponse>>;
