namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>
/// The filters the archive and the dashboard of a department share. <paramref name="StatusCategory"/> is a comma list of kebab categories;
/// <paramref name="From"/> and <paramref name="To"/> are inclusive days in the organization time zone (spec 12 R12).
/// </summary>
public sealed record DepartmentWorkFilter(Guid? ProjectId, Guid? AssigneeId, string? StatusCategory, DateOnly? From, DateOnly? To);
