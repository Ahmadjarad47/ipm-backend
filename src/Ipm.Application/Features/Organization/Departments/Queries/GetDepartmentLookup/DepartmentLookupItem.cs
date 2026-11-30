namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentLookup;

/// <summary>What every signed-in user may see about a department.</summary>
public sealed record DepartmentLookupItem(Guid Id, string Name, bool IsActive, bool IsDefault);
