namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>The department an assignee was picked from (spec 12 R7). Checked for newly added assignees only, and never stored as given.</summary>
public sealed record AssigneeDepartment(Guid UserId, Guid DepartmentId);
