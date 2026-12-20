using Ipm.Domain.Common;
using Ipm.Domain.Config;

namespace Ipm.Domain.Work;

/// <summary>Spec 15.1: hours someone spent on a work item on a day, with what on (the activity) and a note.</summary>
public sealed class TimeEntry : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    Guid? IAuditSubject.AuditWorkItemId => WorkItemId;

    public const decimal MaxHours = 999m;
    public const int CommentMaxLength = 1000;

    private TimeEntry() { }

    private TimeEntry(Guid id) : base(id) { }

    public Guid ProjectId { get; private set; }

    public Guid WorkItemId { get; private set; }

    /// <summary>Whose time it is.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Who wrote it (someone with time.manage may log for others).</summary>
    public Guid LoggedBy { get; private set; }

    public DateOnly SpentOn { get; private set; }

    public decimal Hours { get; private set; }

    public Guid? ActivityId { get; private set; }

    public string Comment { get; private set; } = string.Empty;

    public static Result<TimeEntry> Create(
        Guid projectId, Guid workItemId, Guid userId, Guid loggedBy, DateOnly spentOn, decimal hours, Guid? activityId, string? comment, DateOnly today, Guid? id = null)
    {
        var entry = id is { } fixedId ? new TimeEntry(fixedId) : new TimeEntry();
        entry.ProjectId = projectId;
        entry.WorkItemId = workItemId;
        entry.UserId = userId;
        entry.LoggedBy = loggedBy;
        var updated = entry.Update(spentOn, hours, activityId, comment, today);
        return updated.IsFailure ? updated.Error : entry;
    }

    /// <summary>R3: someone with time.manage gives the entry to another member (checked by the handler).</summary>
    public void ChangeUser(Guid userId) => UserId = userId;

    /// <summary>R1: more than 0 and at most 999 hours (two decimals), a day that is not in the future, a note up to 1000 characters.</summary>
    public Result Update(DateOnly spentOn, decimal hours, Guid? activityId, string? comment, DateOnly today)
    {
        if (hours is <= 0 or > MaxHours)
        {
            return TimeErrors.EntryInvalid("الساعات أكبر من صفر وحتى 999.");
        }

        if (spentOn > today)
        {
            return TimeErrors.EntryInvalid("لا يمكن تسجيل وقت ليوم لم يأت بعد.");
        }

        var note = (comment ?? string.Empty).Trim();
        if (note.Length > CommentMaxLength)
        {
            return TimeErrors.EntryInvalid($"الملاحظة حتى {CommentMaxLength} حرف.");
        }

        SpentOn = spentOn;
        Hours = decimal.Round(hours, 2);
        ActivityId = activityId;
        Comment = note;
        return Result.Success();
    }
}
