using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Projects.Common;

/// <summary>
/// Spec 14 R1–R3: the parent and children of projects. Every project is seen through its own members, so a parent the caller cannot see
/// is only an id (no name), and only visible children are listed and counted.
/// </summary>
internal static class ProjectHierarchy
{
    public sealed record Info(string? ParentName, IReadOnlyList<ProjectChildResponse> Children);

    public static async Task<Dictionary<Guid, Info>> LoadAsync(
        IApplicationDbContext db, UserAccess caller, IReadOnlyCollection<Project> projects, CancellationToken cancellationToken)
    {
        var ids = projects.Select(p => p.Id).ToList();
        var parentIds = projects.Where(p => p.ParentId is not null).Select(p => p.ParentId!.Value).Distinct().ToList();
        var parents = await db.Projects.AsNoTracking()
            .Where(p => parentIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name })
            .ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);
        var children = await db.Projects.AsNoTracking()
            .Where(p => p.ParentId != null && ids.Contains(p.ParentId.Value))
            .OrderBy(p => p.Code)
            .Select(p => new { p.Id, p.Code, p.Name, ParentId = p.ParentId!.Value })
            .ToListAsync(cancellationToken);

        return projects.ToDictionary(
            p => p.Id,
            p => new Info(
                p.ParentId is { } parentId && caller.Can(Permissions.ProjectsView, parentId) ? parents.GetValueOrDefault(parentId) : null,
                [.. children.Where(c => c.ParentId == p.Id && caller.Can(Permissions.ProjectsView, c.Id)).Select(c => new ProjectChildResponse(c.Id, c.Code, c.Name))]));
    }

    public static ProjectResponse With(this ProjectResponse response, Dictionary<Guid, Info> hierarchy) =>
        hierarchy.TryGetValue(response.Id, out var info)
            ? response with { ParentName = info.ParentName, Children = info.Children, ChildCount = info.Children.Count }
            : response;

    /// <summary>
    /// R1: the new parent exists, the caller can see it and edit it, it is not archived, and it is not the project itself or one of its
    /// descendants. <paramref name="projectId"/> is null for a project being created.
    /// </summary>
    public static async Task<Result> EnsureParentAsync(
        IApplicationDbContext db, UserAccess caller, Guid? projectId, Guid parentId, CancellationToken cancellationToken)
    {
        var parent = await db.Projects.AsNoTracking()
            .Where(p => p.Id == parentId)
            .Select(p => new { p.Id, p.IsArchived })
            .SingleOrDefaultAsync(cancellationToken);
        if (parent is null || !caller.Can(Permissions.ProjectsView, parentId) || !caller.Can(Permissions.ProjectsEdit, parentId))
        {
            return ProjectErrors.ParentInvalid;
        }

        if (parent.IsArchived)
        {
            return ProjectErrors.ParentArchived;
        }

        if (projectId is not { } self)
        {
            return Result.Success();
        }

        // Walk up from the new parent: meeting the project means it would become its own ancestor.
        var links = await db.Projects.AsNoTracking()
            .Where(p => p.ParentId != null)
            .Select(p => new { p.Id, ParentId = p.ParentId!.Value })
            .ToDictionaryAsync(p => p.Id, p => p.ParentId, cancellationToken);
        var seen = new HashSet<Guid>();
        for (Guid? at = parentId; at is { } current; at = links.TryGetValue(current, out var up) ? up : null)
        {
            if (current == self)
            {
                return ProjectErrors.ParentCycle;
            }

            if (!seen.Add(current))
            {
                break; // a cycle already in the data: never loop forever
            }
        }

        return Result.Success();
    }
}
