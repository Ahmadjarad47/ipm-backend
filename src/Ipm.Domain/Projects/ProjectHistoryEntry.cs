using Ipm.Domain.Common;
using Ipm.Domain.Work;

namespace Ipm.Domain.Projects;

/// <summary>Spec 15.2: one version of a project's OpenProject journal, written by the import only.</summary>
public sealed class ProjectHistoryEntry : Entity
{
    private ProjectHistoryEntry() { }

    private ProjectHistoryEntry(Guid id) : base(id) { }

    public Guid ProjectId { get; private set; }

    /// <summary>The version of the OpenProject journal.</summary>
    public int JournalVersion { get; private set; }

    public DateTimeOffset At { get; private set; }

    public Guid ActorId { get; private set; }

    public List<HistoryChange> Changes { get; private set; } = [];

    public string Source { get; private set; } = "openproject";

    public static ProjectHistoryEntry Create(Guid id, Guid projectId, int journalVersion, DateTimeOffset at, Guid actorId, IEnumerable<HistoryChange> changes) =>
        new(id) { ProjectId = projectId, JournalVersion = journalVersion, At = at, ActorId = actorId, Changes = [.. changes] };
}
