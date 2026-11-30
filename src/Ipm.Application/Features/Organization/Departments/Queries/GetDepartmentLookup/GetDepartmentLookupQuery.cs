using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentLookup;

/// <summary>Every department by name, for pickers and for naming the department of a user or of an assignment.</summary>
public sealed record GetDepartmentLookupQuery : IQuery<IReadOnlyList<DepartmentLookupItem>>;
