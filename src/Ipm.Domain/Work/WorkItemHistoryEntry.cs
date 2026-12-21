using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>
/// Spec 15.2: one version of a work package's OpenProject journal (what changed, who, when), written by the import only and read-only
/// afterwards. IPM's own changes stay in the audit log.
/// </summary>
public sealed class WorkItemHistoryEntry : Entity
{
    private WorkItemHistoryEntry() { }

    private WorkItemHistoryEntry(Guid id) : base(id) { }

    public Guid WorkItemId { get; private set; }

    /// <summary>The version of the OpenProject journal.</summary>
    public int JournalVersion { get; private set; }

    public DateTimeOffset At { get; private set; }

    public Guid ActorId { get; private set; }

    public List<HistoryChange> Changes { get; private set; } = [];

    public string Source { get; private set; } = "openproject";

    public static WorkItemHistoryEntry Create(Guid id, Guid workItemId, int journalVersion, DateTimeOffset at, Guid actorId, IEnumerable<HistoryChange> changes) =>
        new(id) { WorkItemId = workItemId, JournalVersion = journalVersion, At = at, ActorId = actorId, Changes = [.. changes] };
}
