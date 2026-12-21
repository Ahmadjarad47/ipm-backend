namespace Ipm.Domain.Projects;

/// <summary>Spec 16.4: a project a user starred. A plain row (user, project); adding it twice is still one row (R10).</summary>
public sealed class ProjectFavorite
{
    private ProjectFavorite() { }

    public Guid UserId { get; private init; }

    public Guid ProjectId { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }

    public static ProjectFavorite Create(Guid userId, Guid projectId, DateTimeOffset at) => new() { UserId = userId, ProjectId = projectId, CreatedAt = at };
}
