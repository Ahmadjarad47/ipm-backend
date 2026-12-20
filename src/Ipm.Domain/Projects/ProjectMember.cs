using Ipm.Domain.Common;

namespace Ipm.Domain.Projects;

/// <summary>
/// A user in a project with a role (and, spec 15 R11, extra roles: the permissions inside the project are the union). <see cref="ViaDepartmentId"/>
/// is set when the membership came from a department linked to the project (spec 15 R9), so unlinking it removes only those.
/// Members are changed only through <see cref="Project.SetMembers(IReadOnlyCollection{MemberSpec})"/>, which also moves the project version (ETag).
/// </summary>
public sealed class ProjectMember : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    private ProjectMember() { }

    internal ProjectMember(Guid projectId, MemberSpec spec)
    {
        ProjectId = projectId;
        UserId = spec.UserId;
        Apply(spec);
    }

    public Guid ProjectId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid RoleId { get; private set; }

    /// <summary>Spec 15 R11.</summary>
    public List<Guid> ExtraRoleIds { get; private set; } = [];

    /// <summary>Spec 15 R9: the department this membership came from, or null for a direct one.</summary>
    public Guid? ViaDepartmentId { get; private set; }

    /// <summary>Every role of the member here: the main one first.</summary>
    public IEnumerable<Guid> AllRoleIds => ExtraRoleIds.Prepend(RoleId).Distinct();

    internal bool Same(MemberSpec spec) =>
        RoleId == spec.RoleId && ViaDepartmentId == spec.ViaDepartmentId && ExtraRoleIds.Order().SequenceEqual(Clean(spec).Order());

    internal void Apply(MemberSpec spec)
    {
        RoleId = spec.RoleId;
        ExtraRoleIds = Clean(spec);
        ViaDepartmentId = spec.ViaDepartmentId;
    }

    private static List<Guid> Clean(MemberSpec spec) => [.. (spec.ExtraRoleIds ?? []).Where(r => r != spec.RoleId).Distinct()];
}
