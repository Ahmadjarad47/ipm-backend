using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>
/// One period a user was assigned to a work item (spec 12 R6), with the department they belonged to at that moment, so a later transfer never
/// rewrites history. Opened and closed in the same transaction as the change of <see cref="WorkItem.AssigneeIds"/>.
/// </summary>
public sealed class WorkItemAssignment : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    Guid? IAuditSubject.AuditWorkItemId => WorkItemId;

    private WorkItemAssignment() { }

    public Guid WorkItemId { get; private set; }

    /// <summary>Copied from the item: an item never changes project.</summary>
    public Guid ProjectId { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>The assignee's department at assignment time.</summary>
    public Guid DepartmentId { get; private set; }

    public DateTimeOffset AssignedAt { get; private set; }

    public Guid? AssignedBy { get; private set; }

    public DateTimeOffset? UnassignedAt { get; private set; }

    public Guid? UnassignedBy { get; private set; }

    public static WorkItemAssignment Start(Guid workItemId, Guid projectId, Guid userId, Guid departmentId, DateTimeOffset at, Guid? by) =>
        new() { WorkItemId = workItemId, ProjectId = projectId, UserId = userId, DepartmentId = departmentId, AssignedAt = at, AssignedBy = by };

    /// <summary>Closes the period; a closed one stays as it is.</summary>
    public void End(DateTimeOffset at, Guid? by)
    {
        if (UnassignedAt is not null)
        {
            return;
        }

        UnassignedAt = at;
        UnassignedBy = by;
    }
}
