using Ipm.Domain.Organization;

namespace Ipm.Domain.UnitTests.Organization;

/// <summary>Spec 13: the file row (R7 to R9, R11): the object key, the display name and soft delete.</summary>
public sealed class DepartmentFileTests
{
    private static readonly Guid Department = Guid.NewGuid();
    private static readonly Guid Folder = Guid.NewGuid();

    private static DepartmentFile NewFile(string name = "main.hex", string? contentType = "text/plain", Guid? id = null) =>
        DepartmentFile.Create(id ?? Guid.CreateVersion7(), Folder, Department, name, contentType, 1500, new string('a', 64), Guid.NewGuid());

    [Fact]
    public void R7_the_storage_key_holds_the_department_and_the_id_and_nothing_of_the_name()
    {
        var id = Guid.CreateVersion7();

        var file = NewFile("setup.exe", id: id);

        Assert.Equal($"departments/{Department}/{id}", file.StorageKey);
        Assert.DoesNotContain("setup", file.StorageKey, StringComparison.Ordinal);
        Assert.DoesNotContain(".exe", file.StorageKey, StringComparison.Ordinal);
        Assert.Equal(file.StorageKey, DepartmentFile.StorageKeyFor(Department, id));
        Assert.Equal(id, file.Id);
        Assert.Equal(Folder, file.FolderId);
        Assert.Equal(Department, file.DepartmentId);
        Assert.Equal(1500, file.SizeBytes);
        Assert.False(file.IsDeleted);
    }

    [Theory]
    [InlineData("main.hex", "main.hex")]
    [InlineData("../../x.bin", "x.bin")]
    [InlineData(@"C:\temp\x.bin", "x.bin")]
    [InlineData("a/b\\c/d.txt", "d.txt")]
    [InlineData("  spaced name .txt ", "spaced name .txt")]
    [InlineData("tab\tname.bin", "tabname.bin")]
    [InlineData("تقرير.pdf", "تقرير.pdf")]
    [InlineData("", "file")]
    [InlineData("   ", "file")]
    [InlineData("dir/", "file")]
    [InlineData("..", "file")]
    [InlineData(".", "file")]
    [InlineData("\u0001\u0002", "file")]
    public void R9_the_display_name_loses_any_path_and_control_characters(string name, string expected) =>
        Assert.Equal(expected, DepartmentFile.SanitizeFileName(name));

    [Fact]
    public void R9_the_display_name_is_cut_at_255_characters_and_a_null_name_is_file()
    {
        Assert.Equal(255, DepartmentFile.SanitizeFileName(new string('n', 400)).Length);
        Assert.Equal("file", DepartmentFile.SanitizeFileName(null));
        Assert.Equal("file", NewFile(null!).FileName);
    }

    [Fact]
    public void The_content_type_defaults_to_octet_stream_and_is_cut_at_150_characters()
    {
        Assert.Equal("application/octet-stream", NewFile(contentType: null).ContentType);
        Assert.Equal("application/octet-stream", NewFile(contentType: "  ").ContentType);
        Assert.Equal("text/plain", NewFile(contentType: " text/plain ").ContentType);
        Assert.Equal(150, NewFile(contentType: new string('t', 300)).ContentType.Length);
    }

    [Fact]
    public void R11_soft_delete_stamps_who_and_when_once()
    {
        var file = NewFile();
        var at = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
        var by = Guid.NewGuid();

        Assert.True(file.SoftDelete(at, by));
        Assert.True(file.IsDeleted);
        Assert.Equal(at, file.DeletedAt);
        Assert.Equal(by, file.DeletedBy);

        Assert.False(file.SoftDelete(at.AddHours(1), Guid.NewGuid()));
        Assert.Equal(by, file.DeletedBy);
    }

    [Fact]
    public void The_limits_and_errors_are_the_ones_of_the_spec()
    {
        Assert.Equal(10, DepartmentFile.MaxFilesPerUpload);
        Assert.Equal("DepartmentFile.TooMany", DepartmentFileErrors.TooMany.Code);
        Assert.Equal("DepartmentFile.NotFound", DepartmentFileErrors.NotFound.Code);

        var empty = DepartmentFileErrors.Empty("a.bin");
        Assert.Equal("DepartmentFile.Empty", empty.Code);
        Assert.Contains("a.bin", empty.Description, StringComparison.Ordinal);

        var large = DepartmentFileErrors.TooLarge("big.iso", 200);
        Assert.Equal("DepartmentFile.TooLarge", large.Code);
        Assert.Contains("big.iso", large.Description, StringComparison.Ordinal);
        Assert.Contains("200", large.Description, StringComparison.Ordinal);

        Assert.Equal("FileStorage.Unavailable", DepartmentFileErrors.StorageUnavailable.Code);
        Assert.Equal(Domain.Common.ErrorType.Unavailable, DepartmentFileErrors.StorageUnavailable.Type);
    }
}
