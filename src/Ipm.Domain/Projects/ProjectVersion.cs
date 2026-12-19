using Ipm.Domain.Common;

namespace Ipm.Domain.Projects;

/// <summary>
/// Spec 14.8: a version (release) of one project that work items can be planned into. Called <c>ProjectVersion</c> because every entity
/// already has a <see cref="Entity.Version"/> (the ETag).
/// </summary>
public sealed class ProjectVersion : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    string? IAuditSubject.AuditLabel => Name;

    public const int NameMaxLength = 60;
    public const int DescriptionMaxLength = 2000;

    private ProjectVersion() { }

    private ProjectVersion(Guid id) : base(id) { }

    public Guid ProjectId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Upper case, trimmed: the name is unique inside its project whatever the case (R16).</summary>
    public string NormalizedName { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public DateOnly? StartDate { get; private set; }

    public DateOnly? DueDate { get; private set; }

    public VersionStatus Status { get; private set; }

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public static Result<ProjectVersion> Create(
        Guid projectId, string name, string description, DateOnly? startDate, DateOnly? dueDate, VersionStatus status, Guid? id = null)
    {
        var version = id is { } fixedId ? new ProjectVersion(fixedId) : new ProjectVersion();
        version.ProjectId = projectId;
        var updated = version.Update(name, description, startDate, dueDate, status);
        return updated.IsFailure ? updated.Error : version;
    }

    /// <summary>R16: a name of 1 to 60 characters and, when both dates are given, a due date that is not before the start.</summary>
    public Result Update(string name, string description, DateOnly? startDate, DateOnly? dueDate, VersionStatus status)
    {
        var trimmed = name.Trim();
        if (trimmed.Length is 0 or > NameMaxLength)
        {
            return ProjectVersionErrors.NameInvalid;
        }

        if (startDate is { } start && dueDate is { } due && due < start)
        {
            return ProjectVersionErrors.InvalidDates;
        }

        if (!Enum.IsDefined(status))
        {
            return ProjectVersionErrors.StatusInvalid;
        }

        Name = trimmed;
        NormalizedName = Normalize(trimmed);
        Description = description.Trim();
        StartDate = startDate;
        DueDate = dueDate;
        Status = status;
        return Result.Success();
    }

    /// <summary>R17: only an open version takes a work item that is not in it yet.</summary>
    public bool TakesNewItems => Status == VersionStatus.Open;
}
