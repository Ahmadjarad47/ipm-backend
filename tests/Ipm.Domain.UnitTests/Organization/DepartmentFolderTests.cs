using Ipm.Domain.Organization;

namespace Ipm.Domain.UnitTests.Organization;

/// <summary>Spec 13: the folder name rules (R1), the depth limit (R3), renaming (R6) and soft delete (R5).</summary>
public sealed class DepartmentFolderTests
{
    private static readonly Guid Department = Guid.NewGuid();

    [Theory]
    [InlineData("Firmware", "Firmware")]
    [InlineData("  Build  ", "Build")]
    [InlineData("تقنية المعلومات", "تقنية المعلومات")]
    [InlineData("a.b", "a.b")]
    [InlineData("...", "...")]
    [InlineData("a b - c (1)", "a b - c (1)")]
    public void R1_a_valid_name_is_trimmed(string name, string expected)
    {
        var result = DepartmentFolder.ValidateName(name);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData(" .. ")]
    [InlineData("a/b")]
    [InlineData("/a")]
    [InlineData(@"a\b")]
    [InlineData("tab\there")]
    [InlineData("new\nline")]
    [InlineData("bell\u0007")]
    public void R1_an_invalid_name_is_refused(string? name)
    {
        var result = DepartmentFolder.ValidateName(name);

        Assert.True(result.IsFailure);
        Assert.Equal("DepartmentFolder.InvalidName", result.Error.Code);
    }

    [Fact]
    public void R1_the_name_may_be_120_characters_after_trimming_and_not_more()
    {
        Assert.True(DepartmentFolder.ValidateName($"  {new string('x', DepartmentFolder.NameMaxLength)}  ").IsSuccess);
        Assert.True(DepartmentFolder.ValidateName(new string('x', DepartmentFolder.NameMaxLength + 1)).IsFailure);
    }

    [Fact]
    public void R2_names_that_differ_only_in_case_or_outer_spaces_are_the_same_folder_name()
    {
        Assert.Equal(DepartmentFolder.Normalize("Source Code"), DepartmentFolder.Normalize("  SOURCE code "));
        Assert.NotEqual(DepartmentFolder.Normalize("Build"), DepartmentFolder.Normalize("Builds"));

        var folder = DepartmentFolder.Create(Department, null, " Main FW ");

        Assert.Equal("Main FW", folder.Name);
        Assert.Equal("main fw", folder.NormalizedName);
    }

    [Fact]
    public void Create_makes_a_root_or_a_child_of_the_department_with_a_version_7_id()
    {
        var parent = DepartmentFolder.Create(Department, null, "Parent");
        var child = DepartmentFolder.Create(Department, parent.Id, "Child");
        var seeded = DepartmentFolder.Create(Department, null, "Seeded", Guid.Parse("01970000-0000-7000-8021-000000000001"));

        Assert.Null(parent.ParentId);
        Assert.Equal(parent.Id, child.ParentId);
        Assert.Equal(Department, child.DepartmentId);
        Assert.Equal(7, child.Id.Version);
        Assert.Equal(Guid.Parse("01970000-0000-7000-8021-000000000001"), seeded.Id);
        Assert.False(child.IsDeleted);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(9, true)]
    [InlineData(10, false)]
    [InlineData(11, false)]
    public void R3_a_folder_may_not_be_deeper_than_ten_levels(int parentDepth, bool allowed)
    {
        var result = DepartmentFolder.CheckDepth(parentDepth);

        Assert.Equal(allowed, result.IsSuccess);
        if (!allowed)
        {
            Assert.Equal("DepartmentFolder.TooDeep", result.Error.Code);
        }

        Assert.Equal(10, DepartmentFolder.MaxDepth);
    }

    [Fact]
    public void R6_rename_changes_the_name_and_the_normalized_name_but_not_the_place()
    {
        var parent = Guid.NewGuid();
        var folder = DepartmentFolder.Create(Department, parent, "Old");

        folder.Rename(" New Name ");

        Assert.Equal("New Name", folder.Name);
        Assert.Equal("new name", folder.NormalizedName);
        Assert.Equal(parent, folder.ParentId);
        Assert.Equal(Department, folder.DepartmentId);
    }

    [Fact]
    public void R5_soft_delete_stamps_who_and_when_once()
    {
        var folder = DepartmentFolder.Create(Department, null, "Docs");
        var at = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
        var by = Guid.NewGuid();

        Assert.True(folder.SoftDelete(at, by));
        Assert.True(folder.IsDeleted);
        Assert.Equal(at, folder.DeletedAt);
        Assert.Equal(by, folder.DeletedBy);

        // A second delete changes nothing.
        Assert.False(folder.SoftDelete(at.AddDays(1), Guid.NewGuid()));
        Assert.Equal(at, folder.DeletedAt);
        Assert.Equal(by, folder.DeletedBy);
    }

    [Fact]
    public void The_error_codes_and_statuses_are_the_ones_of_the_spec()
    {
        Assert.Equal(Domain.Common.ErrorType.NotFound, DepartmentFolderErrors.NotFound.Type);
        Assert.Equal(Domain.Common.ErrorType.Validation, DepartmentFolderErrors.InvalidName.Type);
        Assert.Equal(Domain.Common.ErrorType.Conflict, DepartmentFolderErrors.NameTaken.Type);
        Assert.Equal(Domain.Common.ErrorType.Validation, DepartmentFolderErrors.TooDeep.Type);
        Assert.Equal("DepartmentFolder.ImportInvalid", DepartmentFolderErrors.ImportInvalid("x").Code);
        Assert.Contains("x", DepartmentFolderErrors.ImportInvalid("x").Description, StringComparison.Ordinal);
    }
}
