using Ipm.Domain.Common;

namespace Ipm.Domain.Projects;

/// <summary>
/// Spec 15 R9: a department (OpenProject group) that is a member of a project with a role. Its active employees become members with that
/// role (memberships marked with the department), so everything built on "is a member" keeps working.
/// </summary>
public sealed class ProjectDepartment : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    private ProjectDepartment() { }

    internal ProjectDepartment(Guid projectId, Guid departmentId, Guid roleId)
    {
        ProjectId = projectId;
        DepartmentId = departmentId;
        RoleId = roleId;
    }

    public Guid ProjectId { get; private set; }

    public Guid DepartmentId { get; private set; }

    public Guid RoleId { get; private set; }

    internal void ChangeRole(Guid roleId) => RoleId = roleId;
}
