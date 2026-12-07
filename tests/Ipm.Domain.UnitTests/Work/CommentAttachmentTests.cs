using Ipm.Domain.Common;
using Ipm.Domain.Files;
using Ipm.Domain.Work;

namespace Ipm.Domain.UnitTests.Work;

public sealed class CommentAttachmentTests
{
    private static readonly string[] Allowed = ["pdf", "png", "txt", "exe"];

    [Theory]
    [InlineData("../../etc/passwd.txt", "passwd.txt")]
    [InlineData(@"C:\Users\x\report.pdf", "report.pdf")]
    [InlineData("  a\u0000b\u001f.txt  ", "ab.txt")]
    [InlineData("تقرير.pdf", "تقرير.pdf")]
    [InlineData(".txt", "file.txt")]
    [InlineData("..", "file")]
    [InlineData("", "file")]
    [InlineData("a/b/", "file")]
    public void R6_the_name_loses_its_path_and_control_characters(string given, string expected) =>
        Assert.Equal(expected, CommentAttachment.SanitizeFileName(given));

    [Fact]
    public void R6_a_long_name_is_cut_to_255_and_keeps_its_extension()
    {
        var name = CommentAttachment.SanitizeFileName(new string('a', 400) + ".pdf");

        Assert.Equal(CommentAttachment.FileNameMaxLength, name.Length);
        Assert.EndsWith(".pdf", name, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Report.PDF", "pdf")]
    [InlineData("a.tar.gz", "gz")]
    [InlineData("noext", "")]
    [InlineData("trailing.", "")]
    public void The_extension_is_lower_case_without_the_dot(string name, string expected) =>
        Assert.Equal(expected, CommentAttachment.ExtensionOf(name));

    [Theory]
    [InlineData("pdf", true)]
    [InlineData("PNG", true)]
    [InlineData("docx", false)] // not in the list
    [InlineData("exe", false)] // in the list, but always forbidden (09 R3)
    [InlineData("", false)]
    public void R5_the_extension_must_be_allowed_and_never_an_executable(string extension, bool allowed) =>
        Assert.Equal(allowed, CommentAttachment.IsAllowed(extension, Allowed));

    [Fact]
    public void The_storage_key_is_the_month_and_the_id_without_the_name()
    {
        var id = Guid.NewGuid();

        var key = CommentAttachment.StorageKeyFor(id, new DateTimeOffset(2026, 12, 7, 23, 0, 0, TimeSpan.FromHours(-5)));

        Assert.Equal($"comments/2026/12/{id}", key); // UTC: 2026-12-08 04:00 is still December
    }

    [Theory]
    [InlineData("a.png", "image/png", "image/png", true)]
    [InlineData("a.JPG", "image/jpeg", "image/jpeg", true)]
    [InlineData("a.gif", "image/gif", "image/gif", true)]
    [InlineData("a.pdf", "application/pdf", "application/pdf", false)]
    [InlineData("a.txt", "text/plain", "application/octet-stream", false)]
    [InlineData("a.svg", "application/octet-stream", "application/octet-stream", false)]
    [InlineData("a.zip", "application/zip", "application/octet-stream", false)]
    public void R9_the_type_comes_from_the_extension_and_only_pictures_and_pdf_are_served_as_themselves(string name, string stored, string served, bool inline)
    {
        var attachment = CommentAttachment.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, name, 10, new string('a', 64), "comments/2026/12/x", Guid.NewGuid());

        Assert.Equal(stored, attachment.ContentType);
        Assert.Equal(served, attachment.ServedContentType);
        Assert.Equal(inline, attachment.IsInlineImage);
    }

    [Fact]
    public void The_new_attachment_keeps_what_it_was_given()
    {
        var (id, comment, project, user) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var attachment = CommentAttachment.Create(id, comment, project, 2, "x.txt", 5, new string('b', 64), "k", user);

        Assert.Equal((id, comment, project, 2, "x.txt", 5L, "k", user), (attachment.Id, attachment.CommentId, attachment.ProjectId, attachment.Position, attachment.FileName, attachment.SizeBytes, attachment.StorageKey, attachment.UploadedBy));
    }

    [Fact]
    public void R13_a_missing_store_is_a_503_error()
    {
        Assert.Equal(ErrorType.Unavailable, FileErrors.StorageUnavailable.Type);
        Assert.Equal("File.StorageUnavailable", FileErrors.StorageUnavailable.Code);
    }

    [Fact]
    public void R4_R5_the_messages_name_the_file()
    {
        Assert.Contains("a.exe", CommentAttachmentErrors.TypeNotAllowed("a.exe").Description, StringComparison.Ordinal);
        Assert.Contains("big.pdf", CommentAttachmentErrors.TooLarge("big.pdf", 10).Description, StringComparison.Ordinal);
        Assert.Contains("10", CommentAttachmentErrors.TooLarge("big.pdf", 10).Description, StringComparison.Ordinal);
    }
}
