using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Ipm.Domain.Work;

namespace Ipm.Domain.UnitTests.Organization;

public sealed class DepartmentTests
{
    [Fact]
    public void Create_trims_the_text_and_normalizes_the_name()
    {
        var department = Department.Create("  Quality Team  ", "  وصف  ");

        Assert.Equal("Quality Team", department.Name);
        Assert.Equal("QUALITY TEAM", department.NormalizedName);
        Assert.Equal("وصف", department.Description);
        Assert.True(department.IsActive);
        Assert.False(department.IsDefault);
        Assert.Equal(7, department.Id.Version);
    }

    [Fact]
    public void The_seed_can_give_the_id_and_mark_the_default_one()
    {
        var department = Department.Create(Department.DefaultName, null, Department.DefaultId, isDefault: true);

        Assert.Equal(Department.DefaultId, department.Id);
        Assert.True(department.IsDefault);
        Assert.Equal(string.Empty, department.Description);
    }

    [Fact]
    public void R2_names_that_differ_only_in_case_or_outer_spaces_are_the_same()
    {
        Assert.Equal(Department.Normalize("it"), Department.Normalize("  IT "));

        var department = Department.Create("a", null);
        department.Update(" Design ", null);

        Assert.Equal("Design", department.Name);
        Assert.Equal(Department.Normalize("design"), department.NormalizedName);
    }

    [Fact]
    public void R3_the_default_department_is_never_deactivated()
    {
        var department = Department.Create("x", null, isDefault: true);

        var result = department.Deactivate(0);

        Assert.Equal("Department.DefaultCannotBeDeactivated", result.Error.Code);
        Assert.True(department.IsActive);
    }

    [Fact]
    public void R3_a_department_with_active_members_is_not_deactivated_and_the_error_says_how_many()
    {
        var department = Department.Create("x", null);

        var result = department.Deactivate(3);

        Assert.Equal("Department.HasActiveMembers", result.Error.Code);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        Assert.Contains("3", result.Error.Description, StringComparison.Ordinal);
        Assert.True(department.IsActive);
    }

    [Fact]
    public void An_empty_department_can_be_deactivated_and_activated_again()
    {
        var department = Department.Create("x", null);

        Assert.True(department.Deactivate(0).IsSuccess);
        Assert.False(department.IsActive);

        department.Activate();
        Assert.True(department.IsActive);
    }

    [Fact]
    public void A_closed_membership_keeps_its_first_end()
    {
        var from = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var membership = DepartmentMembership.Start(Guid.CreateVersion7(), Department.DefaultId, from, null);
        Assert.Null(membership.ToAt);

        membership.End(from.AddDays(1));
        membership.End(from.AddDays(2));

        Assert.Equal(from.AddDays(1), membership.ToAt);
    }

    [Fact]
    public void R6_a_closed_assignment_keeps_who_ended_it_and_when()
    {
        var at = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var first = Guid.CreateVersion7();
        var assignment = WorkItemAssignment.Start(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Department.DefaultId, at, null);
        Assert.Null(assignment.UnassignedAt);

        assignment.End(at.AddDays(1), first);
        assignment.End(at.AddDays(2), Guid.CreateVersion7());

        Assert.Equal(at.AddDays(1), assignment.UnassignedAt);
        Assert.Equal(first, assignment.UnassignedBy);
        Assert.Equal(Department.DefaultId, assignment.DepartmentId);
    }
}
