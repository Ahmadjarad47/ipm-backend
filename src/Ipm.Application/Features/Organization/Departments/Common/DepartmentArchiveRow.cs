using Ipm.Domain.Config;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>
/// One work item of a department archive. <see cref="CanOpen"/> is false when the caller may see the row but not the item itself
/// (for example through <c>departments.tasks.view</c>); <see cref="Assignees"/> are this department's periods only, oldest first.
/// </summary>
public sealed record DepartmentArchiveRow(
    Guid WorkItemId,
    string Ref,
    string Title,
    Guid ProjectId,
    string ProjectName,
    Guid TypeId,
    Guid StatusId,
    StatusCategory StatusCategory,
    Priority Priority,
    DateOnly? DueDate,
    DateTimeOffset? CompletedAt,
    bool IsArchived,
    bool IsOverdue,
    bool CanOpen,
    IReadOnlyList<DepartmentArchiveAssignee> Assignees);
