using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Caching;
using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Identity.Access;

internal sealed class AccessService(IApplicationDbContext db, ICacheService cache) : IAccessService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private static string Key(Guid userId) => $"perm:{userId}";

    public async Task<UserAccess?> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var cached = await cache.GetAsync<UserAccess>(Key(userId), cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var user = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.IsActive, u.SecurityStamp, u.MustChangePassword, u.RoleIds })
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null)
        {
            return null;
        }

        // Project roles are granted inside a project, never system-wide.
        var roles = await db.Roles
            .AsNoTracking()
            .Where(r => user.RoleIds.Contains(r.Id) && r.Scope == RoleScope.System)
            .Select(r => new { r.Granted, r.Denied })
            .ToListAsync(cancellationToken);

        var granted = roles.SelectMany(r => r.Granted).ToHashSet();
        var denied = roles.SelectMany(r => r.Denied).ToHashSet();

        // What the user project roles give them inside each project they belong to. Spec 15 R11: a member may hold extra roles; each role
        // grants what it grants and denies only its own grants, and the project permissions are the union of the roles.
        var memberships = await db.ProjectMembers.AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => new { m.ProjectId, m.RoleId, m.ExtraRoleIds })
            .ToListAsync(cancellationToken);
        var roleIds = memberships.SelectMany(m => m.ExtraRoleIds.Prepend(m.RoleId)).Distinct().ToList();
        var projectRoles = await db.Roles.AsNoTracking()
            .Where(r => roleIds.Contains(r.Id) && r.Scope == RoleScope.Project)
            .Select(r => new { r.Id, r.Granted, r.Denied })
            .ToDictionaryAsync(r => r.Id, cancellationToken);

        var projectPermissions = memberships.ToDictionary(
            m => m.ProjectId,
            m =>
            {
                var held = m.ExtraRoleIds.Prepend(m.RoleId).Where(projectRoles.ContainsKey).Select(r => projectRoles[r]).ToList();
                return (IReadOnlyList<string>)[.. Permissions.All.Where(p => held.Exists(r => r.Granted.Contains(p) && !r.Denied.Contains(p)))];
            });
        var rolesByProject = memberships.ToDictionary(
            m => m.ProjectId,
            m => (IReadOnlyList<Guid>)[.. m.ExtraRoleIds.Prepend(m.RoleId).Where(projectRoles.ContainsKey).Distinct()]);

        var access = new UserAccess(
            user.Id,
            user.IsActive,
            user.SecurityStamp ?? string.Empty,
            user.MustChangePassword,
            [.. Permissions.All.Where(granted.Contains)],
            [.. Permissions.All.Where(denied.Contains)])
        {
            ProjectPermissions = projectPermissions,
            ProjectRoles = rolesByProject,
        };

        await cache.SetAsync(Key(userId), access, Lifetime, cancellationToken);
        return access;
    }

    public async Task<bool> CanAsync(Guid userId, string permission, Guid? projectId = null, CancellationToken cancellationToken = default)
    {
        var access = await GetAsync(userId, cancellationToken);
        return access is not null && access.Can(permission, projectId);
    }

    public Task InvalidateAsync(Guid userId, CancellationToken cancellationToken = default) =>
        cache.RemoveAsync(Key(userId), cancellationToken);

    public async Task InvalidateRoleAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        // A system role reaches users through their role list; a project role through their memberships.
        var holders = await db.Users.Where(u => u.RoleIds.Contains(roleId)).Select(u => u.Id).ToListAsync(cancellationToken);
        var members = await db.ProjectMembers.Where(m => m.RoleId == roleId || m.ExtraRoleIds.Contains(roleId)).Select(m => m.UserId).Distinct().ToListAsync(cancellationToken);

        foreach (var id in holders.Union(members))
        {
            await InvalidateAsync(id, cancellationToken);
        }
    }
}
