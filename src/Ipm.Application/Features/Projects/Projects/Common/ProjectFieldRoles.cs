using System.Text.Json;
using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Projects.Common;

/// <summary>
/// Spec 16 R11: when the project field values are saved, everyone chosen in a user field that gives a role becomes a member with that role,
/// or gets it as an extra role when they are a member with another one. Taking someone out of the field leaves their membership alone.
/// Inactive users are skipped (they cannot be members, part 04 R7).
/// </summary>
internal static class ProjectFieldRoles
{
    /// <summary>
    /// Returns the users whose membership changed (their cached access must be dropped after saving). <paramref name="held"/> is what the
    /// caller holds in the project: handing out a role needs every permission of it (part 04 R8).
    /// </summary>
    public static async Task<Result<IReadOnlyList<Guid>>> ApplyAsync(
        IApplicationDbContext db, Project project, IReadOnlyDictionary<string, JsonElement> fields, IReadOnlyCollection<string> held,
        CancellationToken cancellationToken)
    {
        var definitions = await db.ProjectFields.AsNoTracking()
            .Where(f => f.IsActive && f.Type == FieldType.User && f.GrantsRoleId != null)
            .ToListAsync(cancellationToken);
        var wanted = definitions
            .Where(d => fields.ContainsKey(d.Key))
            .SelectMany(d => ProjectFieldValues.Strings(fields[d.Key])
                .Select(s => Guid.TryParse(s, out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .Select(id => (UserId: id, RoleId: d.GrantsRoleId!.Value)))
            .ToList();
        if (wanted.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        var userIds = wanted.Select(w => w.UserId).Distinct().ToList();
        var roleIds = wanted.Select(w => w.RoleId).Distinct().ToList();
        var active = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id) && u.IsActive).Select(u => u.Id).ToListAsync(cancellationToken);
        var roles = await db.Roles.AsNoTracking().Where(r => roleIds.Contains(r.Id) && r.Scope == RoleScope.Project).ToDictionaryAsync(r => r.Id, cancellationToken);

        var specs = project.Members.ToDictionary(m => m.UserId, m => new MemberSpec(m.UserId, m.RoleId, [.. m.ExtraRoleIds], m.ViaDepartmentId));
        var changed = new List<Guid>();
        var used = new HashSet<Guid>();
        foreach (var (userId, roleId) in wanted.Where(w => active.Contains(w.UserId) && roles.ContainsKey(w.RoleId)))
        {
            if (!specs.TryGetValue(userId, out var spec))
            {
                specs[userId] = new MemberSpec(userId, roleId, []);
            }
            else if (spec.RoleId != roleId && spec.ExtraRoleIds?.Contains(roleId) != true)
            {
                specs[userId] = spec with { ExtraRoleIds = [.. spec.ExtraRoleIds ?? [], roleId] };
            }
            else
            {
                continue;
            }

            used.Add(roleId);
            if (!changed.Contains(userId))
            {
                changed.Add(userId);
            }
        }

        if (changed.Count == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        var missing = used.SelectMany(r => roles[r].EffectivePermissions).Where(p => !held.Contains(p)).Distinct().ToList();
        if (missing.Count > 0)
        {
            return RoleErrors.PermissionNotGrantable(missing);
        }

        var set = project.SetMembers([.. specs.Values]);
        return set.IsFailure ? set.Error : Result.Success<IReadOnlyList<Guid>>(changed);
    }
}
