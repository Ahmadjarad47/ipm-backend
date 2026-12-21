using System.Text.Json;
using Ipm.Domain.Common;
using Ipm.Domain.Config;

namespace Ipm.Domain.Work;

/// <summary>
/// A unit of work inside a project (feature, task, bug…). The <see cref="Ref"/> (<c>ERP-104</c>) never changes. Assignees and
/// custom field values are columns of the item itself, so changing them moves its version (ETag) and shows in audit_log (R2).
/// The status moves only through a transition (R7), the type only through a type change (R10), and the parent only through
/// <see cref="SetParent"/> (R6). Never deleted, only archived (R3).
/// </summary>
public sealed class WorkItem : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    Guid? IAuditSubject.AuditWorkItemId => Id;

    string? IAuditSubject.AuditLabel => Ref;


    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 50000;

    private WorkItem() { }

    private WorkItem(Guid id) : base(id) { }

    public Guid ProjectId { get; private set; }

    public int Number { get; private set; }

    public string Ref { get; private set; } = string.Empty;

    public Guid TypeId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public Guid StatusId { get; private set; }

    public Priority Priority { get; private set; }

    public DateOnly? StartDate { get; private set; }

    public DateOnly? DueDate { get; private set; }

    public Guid? ParentId { get; private set; }

    public List<Guid> AssigneeIds { get; private set; } = [];

    public Dictionary<string, JsonElement> Fields { get; private set; } = [];

    public bool IsArchived { get; private set; }

    /// <summary>When the item reached a status of the done category; null while it is in any other one (spec 12 R10).</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Spec 14 R10: the one person answerable for the item (OpenProject's «accountable»), apart from the assignees.</summary>
    public Guid? AccountableId { get; private set; }

    /// <summary>Spec 14 R17: the version (release) of the project the item is planned into.</summary>
    public Guid? VersionId { get; private set; }

    /// <summary>Spec 14 R13: the planned work in hours.</summary>
    public decimal? EstimateHours { get; private set; }

    /// <summary>Spec 14 R13: the work left in hours, never more than <see cref="EstimateHours"/>.</summary>
    public decimal? RemainingHours { get; private set; }

    /// <summary>Spec 14 R14: 0 to 100; typed by hand, or taken from the status when progress follows the status.</summary>
    public int? ProgressPercent { get; private set; }

    public const decimal MaxHours = 99999m;

    /// <summary>
    /// Spec 14 R10, R13, R14, R17: the planning values. Membership of the accountable, the version's project and status, and the progress
    /// mode are checked by the handler; the shape of the numbers here.
    /// </summary>
    public Result SetPlanning(Guid? accountableId, Guid? versionId, decimal? estimateHours, decimal? remainingHours, int? progressPercent)
    {
        if (!ValidHours(estimateHours) || !ValidHours(remainingHours)
            || (estimateHours is { } estimate && remainingHours is { } remaining && remaining > estimate))
        {
            return WorkItemErrors.HoursInvalid;
        }

        if (progressPercent is < 0 or > 100)
        {
            return WorkItemErrors.ProgressInvalid;
        }

        var previous = AccountableId;
        AccountableId = accountableId;
        if (accountableId is { } accountable && accountable != previous)
        {
            RaiseDomainEvent(new Ipm.Domain.Activity.Events.WorkItemAccountableChanged(Id, ProjectId, Ref, Title, accountable)); // spec 16 R12
        }

        VersionId = versionId;
        EstimateHours = estimateHours is { } e ? decimal.Round(e, 2) : null;
        RemainingHours = remainingHours is { } r ? decimal.Round(r, 2) : null;
        ProgressPercent = progressPercent;
        return Result.Success();
    }

    /// <summary>Spec 14 R14: when progress follows the status, every move sets it.</summary>
    public void SetProgressFromStatus(int? percent) => ProgressPercent = percent ?? 0;

    private static bool ValidHours(decimal? hours) => hours is null or (>= 0 and <= MaxHours);

    /// <summary>The ref of an item: the project code, a dash, and the number.</summary>
    public static string MakeRef(string projectCode, int number) => $"{projectCode}-{number}";

    /// <summary>R1. <paramref name="id"/> is only given by the seed, to keep it idempotent. Field values are checked by <see cref="WorkItemFieldValues"/>.</summary>
    public static Result<WorkItem> Create(
        Guid projectId, string projectCode, int number, Guid typeId, Guid statusId, string title, string description, Priority priority,
        DateOnly? startDate, DateOnly? dueDate, Guid? parentId, IEnumerable<Guid> assigneeIds, IReadOnlyDictionary<string, JsonElement>? fields, Guid? id = null)
    {
        var item = id is { } fixedId ? new WorkItem(fixedId) : new WorkItem();
        item.ProjectId = projectId;
        item.Number = number;
        item.Ref = MakeRef(projectCode, number);
        item.TypeId = typeId;
        item.StatusId = statusId;
        item.ParentId = parentId;

        var updated = item.Update(title, description, priority, startDate, dueDate, assigneeIds, fields);
        return updated.IsFailure ? updated.Error : item;
    }

    /// <summary>R2: the plain fields. The due date is not before the start date.</summary>
    public Result Update(
        string title, string description, Priority priority, DateOnly? startDate, DateOnly? dueDate, IEnumerable<Guid> assigneeIds,
        IReadOnlyDictionary<string, JsonElement>? fields)
    {
        if (startDate is { } start && dueDate is { } due && due < start)
        {
            return WorkItemErrors.InvalidDates;
        }

        Title = title.Trim();
        Description = description.Trim();
        Priority = priority;
        StartDate = startDate;
        DueDate = dueDate;
        ApplyAssignees(assigneeIds);
        Fields = WorkItemFieldValues.Normalize(fields);
        return Result.Success();
    }

    /// <summary>R12: the bulk actions change one thing at a time.</summary>
    public void SetAssignees(IEnumerable<Guid> assigneeIds) => ApplyAssignees(assigneeIds);

    /// <summary>Part 08 R11: the one place the assignees change, so the people added and removed are told.</summary>
    private void ApplyAssignees(IEnumerable<Guid> assigneeIds)
    {
        var previous = AssigneeIds;
        AssigneeIds = [.. assigneeIds.Distinct()];
        var added = AssigneeIds.Where(a => !previous.Contains(a)).ToList();
        var removed = previous.Where(a => !AssigneeIds.Contains(a)).ToList();
        if (added.Count > 0 || removed.Count > 0)
        {
            RaiseDomainEvent(new Ipm.Domain.Activity.Events.WorkItemAssigneesChanged(Id, ProjectId, Ref, Title, added, removed));
        }
    }

    /// <summary>R12.</summary>
    public void SetPriority(Priority priority) => Priority = priority;

    /// <summary>R12: the due date is not before the start date.</summary>
    public Result SetDueDate(DateOnly? dueDate)
    {
        if (StartDate is { } start && dueDate is { } due && due < start)
        {
            return WorkItemErrors.InvalidDates;
        }

        DueDate = dueDate;
        return Result.Success();
    }

    /// <summary>R2: a read-only (archived) item is refused.</summary>
    public Result EnsureEditable() => IsArchived ? WorkItemErrors.Archived : Result.Success();

    /// <summary>R3: the handler checks that no active children are left.</summary>
    public void Archive() => IsArchived = true;

    /// <summary>
    /// R7: the only way the status changes. The workflow rules are checked by the handler. <paramref name="category"/> is the one of the new
    /// status: reaching done keeps the first completion time, any other category clears it (spec 12 R10).
    /// </summary>
    public void MoveTo(Guid statusId, StatusCategory category, DateTimeOffset at)
    {
        var from = StatusId;
        StatusId = statusId;
        CompletedAt = category == StatusCategory.Done ? CompletedAt ?? at : null;
        if (from != statusId)
        {
            RaiseDomainEvent(new Ipm.Domain.Activity.Events.WorkItemStatusChanged(Id, ProjectId, Ref, Title, from, statusId));
        }
    }

    /// <summary>R6: the handler checks the parent (same project, allowed type, no cycle).</summary>
    public void SetParent(Guid? parentId) => ParentId = parentId;

    /// <summary>R10: the handler checks the conflicts first. The status may change when the new type workflow starts elsewhere.</summary>
    public void ChangeType(Guid typeId, IReadOnlyDictionary<string, JsonElement> fields)
    {
        TypeId = typeId;
        Fields = WorkItemFieldValues.Normalize(fields);
    }
}
