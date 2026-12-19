using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>
/// Spec 14.6: someone who follows a work item and is told when its status changes or a comment is added (R12). A row of its own, so
/// following never changes the item's ETag, and «what I follow» is a plain query by user.
/// </summary>
public sealed class WorkItemWatcher : Entity
{
    private WorkItemWatcher() { }

    private WorkItemWatcher(Guid id) : base(id) { }

    public Guid WorkItemId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Who added the watcher (themselves, someone with tasks.edit, or the system when the item was created).</summary>
    public Guid? CreatedBy { get; private set; }

    public static WorkItemWatcher Create(Guid workItemId, Guid userId, DateTimeOffset at, Guid? by, Guid? id = null)
    {
        var watcher = id is { } fixedId ? new WorkItemWatcher(fixedId) : new WorkItemWatcher();
        watcher.WorkItemId = workItemId;
        watcher.UserId = userId;
        watcher.CreatedAt = at;
        watcher.CreatedBy = by;
        return watcher;
    }
}
