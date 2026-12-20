using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Projects.Common;

/// <summary>
/// Spec 15 R9, R10: a department linked to a project makes its active employees members (marked with the department). Direct members stay
/// as they are; a membership that came from a department goes when the link goes or the employee leaves the department (the owner stays,
/// as a direct member). Nothing is saved here; the caller saves and refreshes the permissions of the users returned.
/// </summary>
internal static class DepartmentMembers
{
    /// <summary>R9: brings the department memberships of one project (tracked, with members and departments) in line with its links.</summary>
    public static async Task<IReadOnlyList<Guid>> SyncProjectAsync(IApplicationDbContext db, Project project, CancellationToken cancellationToken)
    {
        var links = project.Departments.ToDictionary(d => d.DepartmentId, d => d.RoleId);
        var departmentIds = links.Keys.ToList();
        var employees = await db.Users.AsNoTracking()
            .Where(u => u.IsActive && departmentIds.Contains(u.DepartmentId))
            .Select(u => new { u.Id, u.DepartmentId })
            .ToListAsync(cancellationToken);

        var specs = new List<MemberSpec>();
        var touched = new HashSet<Guid>();
        foreach (var member in project.Members)
        {
            if (member.ViaDepartmentId is not { } via)
            {
                specs.Add(new MemberSpec(member.UserId, member.RoleId, member.ExtraRoleIds));
                continue;
            }

            var stillThere = links.ContainsKey(via) && employees.Exists(e => e.Id == member.UserId && e.DepartmentId == via);
            if (stillThere)
            {
                specs.Add(new MemberSpec(member.UserId, links[via], member.ExtraRoleIds, via));
                touched.Add(member.UserId);
            }
            else if (member.UserId == project.OwnerId)
            {
                specs.Add(new MemberSpec(member.UserId, member.RoleId, member.ExtraRoleIds)); // the owner always stays, now as a direct member
            }
            else
            {
                touched.Add(member.UserId);
            }
        }

        foreach (var employee in employees.Where(e => specs.TrueForAll(s => s.UserId != e.Id)))
        {
            specs.Add(new MemberSpec(employee.Id, links[employee.DepartmentId], [], employee.DepartmentId));
            touched.Add(employee.Id);
        }

        var set = project.SetMembers(specs);
        if (set.IsFailure)
        {
            throw new InvalidOperationException(set.Error.Description);
        }

        return [.. touched];
    }

    /// <summary>R10: after a user joined a department (new user or move), the projects linked to the old and the new department follow.</summary>
    public static async Task SyncUserAsync(IApplicationDbContext db, Guid? fromDepartmentId, Guid toDepartmentId, CancellationToken cancellationToken)
    {
        var projectIds = await db.ProjectDepartments.AsNoTracking()
            .Where(d => d.DepartmentId == toDepartmentId || d.DepartmentId == fromDepartmentId)
            .Select(d => d.ProjectId)
            .Distinct()
            .ToListAsync(cancellationToken);
        if (projectIds.Count == 0)
        {
            return;
        }

        var projects = await db.Projects.Include(p => p.Members).Include(p => p.Departments).Where(p => projectIds.Contains(p.Id)).ToListAsync(cancellationToken);
        foreach (var project in projects)
        {
            await SyncProjectAsync(db, project, cancellationToken);
        }
    }
}
