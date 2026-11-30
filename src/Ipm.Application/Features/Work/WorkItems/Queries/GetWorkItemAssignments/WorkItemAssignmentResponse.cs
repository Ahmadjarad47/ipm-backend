namespace Ipm.Application.Features.Work.WorkItems.Queries.GetWorkItemAssignments;

/// <summary>
/// One period of one assignee. <see cref="DepartmentId"/> is their department at assignment time; <see cref="UnassignedAt"/> is null while the
/// assignment is open.
/// </summary>
public sealed record WorkItemAssignmentResponse(
    Guid Id,
    Guid UserId,
    Guid DepartmentId,
    DateTimeOffset AssignedAt,
    Guid? AssignedBy,
    DateTimeOffset? UnassignedAt,
    Guid? UnassignedBy);
