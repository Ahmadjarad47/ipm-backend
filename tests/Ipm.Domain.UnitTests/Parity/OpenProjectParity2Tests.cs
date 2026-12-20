using Ipm.Domain.Config;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;

namespace Ipm.Domain.UnitTests.Parity;

/// <summary>The domain rules of docs/modules/15-openproject-parity-2.md (R1, R5, R8, R9, R11, R12).</summary>
public sealed class OpenProjectParity2Tests
{
    private static readonly DateOnly Today = new(2026, 12, 20);

    private static Project NewProject(Guid owner) =>
        Project.Create("ERP", "مشروع", "", owner, Guid.NewGuid(), new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), [Guid.Empty], Guid.Empty).Value;

    [Fact]
    public void R1_time_entry_hours_day_and_note()
    {
        TimeEntry Make(decimal hours, DateOnly day, string? note = null) =>
            TimeEntry.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), day, hours, null, note, Today).Value;

        Assert.True(TimeEntry.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Today, 0, null, null, Today).IsFailure);
        Assert.True(TimeEntry.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Today, 1000, null, null, Today).IsFailure);
        Assert.True(TimeEntry.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Today.AddDays(1), 1, null, null, Today).IsFailure);
        Assert.True(TimeEntry.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Today, 1, null, new string('x', 1001), Today).IsFailure);

        var entry = Make(1.555m, Today, "  نشر  ");
        Assert.NotNull(entry);
        Assert.Equal(1.56m, entry.Hours);
        Assert.Equal("نشر", entry.Comment);
    }

    [Fact]
    public void R5_a_default_activity_must_be_active()
    {
        Assert.True(TimeActivity.Create("Development", 1, false, true).IsFailure);
        var activity = TimeActivity.Create(" Testing ", 2, true, true).Value;
        Assert.Equal("Testing", activity.Name);
        activity.ClearDefault();
        Assert.False(activity.IsDefault);
    }

    [Fact]
    public void R8_only_the_openproject_emoji_are_allowed()
    {
        Assert.True(CommentReaction.IsAllowed("thumbs_up"));
        Assert.True(CommentReaction.IsAllowed("rocket"));
        Assert.False(CommentReaction.IsAllowed("skull"));
    }

    [Fact]
    public void R9_R11_members_keep_extra_roles_and_their_department()
    {
        var owner = Guid.NewGuid();
        var project = NewProject(owner);
        var role = Guid.NewGuid();
        var extra = Guid.NewGuid();
        var department = Guid.NewGuid();
        var viaDepartment = Guid.NewGuid();

        Assert.True(project.SetMembers([new MemberSpec(owner, role, [extra, role, extra]), new MemberSpec(viaDepartment, role, null, department)]).IsSuccess);
        var first = project.Members.Single(m => m.UserId == owner);
        Assert.Equal([extra], first.ExtraRoleIds);
        Assert.Equal([role, extra], first.AllRoleIds);
        Assert.Equal(department, project.Members.Single(m => m.UserId == viaDepartment).ViaDepartmentId);

        // The old (user, role) form keeps what a member already had.
        var revision = project.MembersRevision;
        Assert.True(project.SetMembers([(owner, role), (viaDepartment, role)]).IsSuccess);
        Assert.Equal([extra], project.Members.Single(m => m.UserId == owner).ExtraRoleIds);
        Assert.Equal(revision, project.MembersRevision);

        Assert.True(project.SetDepartments([(department, role)]).IsSuccess);
        Assert.Equal(revision + 1, project.MembersRevision);
        Assert.True(project.SetDepartments([(department, role), (department, extra)]).IsFailure);
    }

    [Fact]
    public void R12_a_transition_without_rules_is_open()
    {
        var open = new WorkflowTransition(Guid.NewGuid(), Guid.NewGuid(), null, false, false, false);
        var ruled = open with { Rules = [new TransitionRule(Guid.NewGuid(), TransitionCondition.Author)] };
        Assert.False(open.IsRestricted);
        Assert.True(ruled.IsRestricted);
    }
}
