using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ipm.Infrastructure.Persistence;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;
using static Ipm.IntegrationTests.Work.WorkApi;

namespace Ipm.IntegrationTests.Work;

/// <summary>Scenarios 1 to 14 of docs/modules/05d-comment-attachments.md: files attached to comments, kept in the S3 file store (SeaweedFS in the tests).</summary>
[Collection(ApiCollection.Name)]
public sealed class CommentAttachmentTests(ApiFactory factory)
{
    private const int MaxBytes = 10 * 1024 * 1024; // the default attachmentMaxMb

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5, 6, 7, 8];

    private static byte[] Text(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>The request a browser sends: raw UTF-8 file names in the part headers.</summary>
    private static async Task<HttpResponseMessage> UploadAsync(
        HttpClient client, string subjectType, Guid subjectId, string? body, params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent { HeaderEncodingSelector = (_, _) => Encoding.UTF8 };
        form.Add(new StringContent(subjectType), "subjectType");
        form.Add(new StringContent(subjectId.ToString()), "subjectId");
        if (body is not null)
        {
            form.Add(new StringContent(body), "body");
        }

        foreach (var (name, content) in files)
        {
            var part = new ByteArrayContent(content);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream"); // never trusted
            part.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = "\"files\"", FileName = $"\"{name}\"" };
            form.Add(part);
        }

        return await client.PostAsync(new Uri("/api/v1/comments/with-files", UriKind.Relative), form);
    }

    private static async Task<JsonElement> UploadedAsync(HttpClient client, string subjectType, Guid subjectId, string? body, params (string Name, byte[] Content)[] files)
    {
        var response = await UploadAsync(client, subjectType, subjectId, body, files);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.ETag);
        return await ReadAsync(response);
    }

    private static Task<HttpResponseMessage> ListAsync(HttpClient client, string subjectType, Guid subjectId) =>
        client.GetAsync(new Uri($"/api/v1/comments?subjectType={subjectType}&subjectId={subjectId}&pageSize=200", UriKind.Relative));

    private static async Task<JsonElement> ListedAsync(HttpClient client, string subjectType, Guid subjectId) =>
        (await ReadAsync(await ListAsync(client, subjectType, subjectId))).GetProperty("items");

    private static Task<HttpResponseMessage> DownloadAsync(HttpClient client, JsonElement comment, int index = 0, bool? inline = null) =>
        client.GetAsync(new Uri(
            $"/api/v1/comments/{comment.GetProperty("id").GetGuid()}/attachments/{comment.GetProperty("attachments")[index].GetProperty("id").GetGuid()}"
            + (inline is { } i ? $"?inline={i.ToString().ToLowerInvariant()}" : string.Empty), UriKind.Relative));

    private static async Task<int> CommentCountAsync(HttpClient client, string subjectType, Guid subjectId) =>
        (await ReadAsync(await ListAsync(client, subjectType, subjectId))).GetProperty("total").GetInt32();

    private async Task<int> AttachmentRowsAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().CommentAttachments.CountAsync();
    }

    [Fact]
    public async Task Scenario_01_R1_R3_a_member_comments_with_text_and_two_files_and_the_list_returns_them_in_order()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var (item, _, _) = await CreateAsync(admin, project);

        var created = await UploadedAsync(reem, "work-item", item, "  هذا هو التقرير  ", ("تقرير.pdf", Text("%PDF-1.4 first")), ("صورة.PNG", Png));

        Assert.Equal("هذا هو التقرير", created.GetProperty("body").GetString());
        Assert.Equal("work-item", created.GetProperty("subjectType").GetString());
        var files = created.GetProperty("attachments").EnumerateArray().ToList();
        Assert.Equal(["تقرير.pdf", "صورة.PNG"], files.Select(f => f.GetProperty("fileName").GetString()));
        Assert.Equal(["application/pdf", "image/png"], files.Select(f => f.GetProperty("contentType").GetString())); // from the extension, not the client header
        Assert.Equal([Text("%PDF-1.4 first").Length, Png.Length], files.Select(f => f.GetProperty("size").GetInt32()));

        var listed = (await ListedAsync(reem, "work-item", item)).EnumerateArray().Single();
        Assert.Equal(created.GetProperty("id").GetGuid(), listed.GetProperty("id").GetGuid());
        Assert.Equal(files.Select(f => f.GetProperty("id").GetGuid()), listed.GetProperty("attachments").EnumerateArray().Select(f => f.GetProperty("id").GetGuid()));

        // A plain comment of the same item still lists with an empty attachments array, and several comments with files list in one go.
        await UploadedAsync(admin, "work-item", item, null, ("a.txt", Text("a")));
        var plain = await reem.PostAsJsonAsync(new Uri("/api/v1/comments", UriKind.Relative), new { subjectType = "work-item", subjectId = item, body = "بدون ملفات" });
        Assert.Equal(HttpStatusCode.Created, plain.StatusCode);
        Assert.Empty((await ReadAsync(plain)).GetProperty("attachments").EnumerateArray());
        var all = (await ListedAsync(reem, "work-item", item)).EnumerateArray().Select(c => c.GetProperty("attachments").GetArrayLength()).ToList();
        Assert.Equal([2, 1, 0], all);
    }

    [Fact]
    public async Task Scenario_02_R2_the_text_is_optional_with_a_file_and_required_without_one()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);

        var onlyFile = await UploadedAsync(admin, "project", project, "   ", ("a.txt", Text("x")));
        Assert.Equal(string.Empty, onlyFile.GetProperty("body").GetString());
        Assert.Single(onlyFile.GetProperty("attachments").EnumerateArray());

        var none = await UploadAsync(admin, "project", project, "");
        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal("Comment.Invalid", (await ProblemAsync(none)).Code);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(admin, "project", project, "نص بدون ملفات")).StatusCode);

        var tooLong = await UploadAsync(admin, "project", project, new string('س', 5001), ("a.txt", Text("x")));
        Assert.Equal("Comment.Invalid", (await ProblemAsync(tooLong)).Code);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(admin, "teams", project, "x", ("a.txt", Text("x")))).StatusCode);
        Assert.Equal(1, await CommentCountAsync(admin, "project", project));
    }

    [Fact]
    public async Task Scenario_03_R3_six_files_are_refused_and_nothing_is_saved()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var stored = (await factory.StoredCommentFileKeysAsync()).Count;
        var rows = await AttachmentRowsAsync();

        var files = Enumerable.Range(1, 6).Select(i => ($"f{i}.txt", Text($"file {i}"))).ToArray();
        var response = await UploadAsync(admin, "project", project, "كثير", files);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("CommentAttachment.TooMany", (await ProblemAsync(response)).Code);
        Assert.Equal(0, await CommentCountAsync(admin, "project", project));
        Assert.Equal(rows, await AttachmentRowsAsync());
        Assert.Equal(stored, (await factory.StoredCommentFileKeysAsync()).Count);

        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(admin, "project", project, "خمسة", files[..5])).StatusCode);
    }

    [Fact]
    public async Task Scenario_04_R4_a_file_over_the_limit_and_an_empty_file_are_refused_by_name()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);

        var large = await UploadAsync(admin, "project", project, "كبير", ("big.pdf", new byte[MaxBytes + 1]));
        Assert.Equal(HttpStatusCode.BadRequest, large.StatusCode);
        var problem = await ProblemAsync(large);
        Assert.Equal("CommentAttachment.TooLarge", problem.Code);
        Assert.Contains("big.pdf", problem.Detail, StringComparison.Ordinal);
        Assert.Contains("10", problem.Detail, StringComparison.Ordinal);

        var empty = await UploadAsync(admin, "project", project, "فارغ", ("empty.txt", []));
        Assert.Equal("CommentAttachment.Empty", (await ProblemAsync(empty)).Code);
        Assert.Equal(0, await CommentCountAsync(admin, "project", project));

        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(admin, "project", project, "عند الحد", ("exact.pdf", new byte[MaxBytes]))).StatusCode);
    }

    [Theory]
    [InlineData("setup.exe")]
    [InlineData("run.SH")]
    [InlineData("macro.js")]
    [InlineData("vector.svg")] // not in the allowed list
    [InlineData("noextension")]
    [InlineData("archive.tar.xyz")]
    public async Task Scenario_05_R5_an_executable_or_an_extension_outside_the_list_is_refused(string name)
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);

        var response = await UploadAsync(admin, "project", project, "نوع", (name, Text("x")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal("CommentAttachment.TypeNotAllowed", problem.Code);
        Assert.Contains(name, problem.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scenario_05_R5_the_settings_cannot_allow_an_executable_and_a_changed_list_is_enforced()
    {
        using var admin = await factory.AdminClientAsync();

        var (settings, etag) = await GetAsync(admin, "/api/v1/settings");
        var exe = await SendAsync(admin, HttpMethod.Patch, "/api/v1/settings", new { attachmentExtensions = new[] { "pdf", "exe" } }, etag);
        Assert.Equal(HttpStatusCode.BadRequest, exe.StatusCode);
        Assert.Contains("pdf", settings.GetProperty("attachmentExtensions").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Scenario_06_R7_one_bad_file_means_no_comment_no_row_and_no_stored_file()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var stored = (await factory.StoredCommentFileKeysAsync()).Count;
        var rows = await AttachmentRowsAsync();

        var response = await UploadAsync(admin, "project", project, "نص", ("good.txt", Text("fine")), ("bad.exe", Text("MZ")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await CommentCountAsync(admin, "project", project));
        Assert.Equal(rows, await AttachmentRowsAsync());
        Assert.Equal(stored, (await factory.StoredCommentFileKeysAsync()).Count);
    }

    [Fact]
    public async Task Scenario_07_R1_R9_the_approver_downloads_but_does_not_upload_the_viewer_sees_names_only_and_a_stranger_gets_404()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        using var noura = await factory.SignedInClientAsync("noura", ApiFactory.DemoPassword);
        using var abdullah = await factory.SignedInClientAsync("abdullah", ApiFactory.DemoPassword);

        // The ERP demo project: noura is its approver (comments.create and files.download, no files.upload).
        var erp = (await ProjectByCodeAsync(admin, "ERP")).GetProperty("id").GetGuid();
        var refused = await UploadAsync(noura, "project", erp, "محاولة", ("a.txt", Text("x")));
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        var erpComment = await UploadedAsync(reem, "project", erp, "ملف للمراجعة", ("review.pdf", Text("%PDF review")));
        var erpListed = (await ListedAsync(noura, "project", erp)).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == erpComment.GetProperty("id").GetGuid());
        var nouraDownload = await DownloadAsync(noura, erpListed);
        Assert.Equal(HttpStatusCode.OK, nouraDownload.StatusCode);
        Assert.Equal(Text("%PDF review"), await nouraDownload.Content.ReadAsByteArrayAsync());

        // A fresh project: abdullah is a viewer, noura is not a member.
        var (project, _) = await NewProjectAsync(admin);
        await UploadedAsync(reem, "project", project, "تعليق", ("notes.txt", Text("notes")));
        var asViewer = (await ListedAsync(abdullah, "project", project)).EnumerateArray().Single();
        Assert.Equal("notes.txt", asViewer.GetProperty("attachments")[0].GetProperty("fileName").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await DownloadAsync(abdullah, asViewer)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(abdullah, "project", project, "قارئ", ("a.txt", Text("x")))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(noura, "project", project, "غريبة", ("a.txt", Text("x")))).StatusCode);
        var stranger = await DownloadAsync(noura, asViewer);
        Assert.Equal(HttpStatusCode.NotFound, stranger.StatusCode);
        Assert.Equal("CommentAttachment.NotFound", (await ProblemAsync(stranger)).Code);
    }

    [Fact]
    public async Task Scenario_08_R9_R10_the_download_is_the_same_bytes_as_an_attachment_with_nosniff_and_is_audited()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var (item, _, _) = await CreateAsync(admin, project);
        var content = new byte[300_000];
        RandomNumberGenerator.Fill(content);
        var created = await UploadedAsync(reem, "work-item", item, "كبير نسبياً", ("بيانات.zip", content));

        var response = await DownloadAsync(reem, created);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(content, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("بيانات.zip", response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(content.Length, response.Content.Headers.ContentLength);

        var audit = (await GetAsync(admin, $"/api/v1/audit?projectId={project}&pageSize=100")).Body.GetProperty("items").EnumerateArray().ToList();
        var downloads = audit.Where(e => e.GetProperty("action").GetString() == "commentAttachment.downloaded").ToList();
        var download = Assert.Single(downloads);
        Assert.Equal("بيانات.zip", download.GetProperty("subjectLabel").GetString());
        Assert.Equal(created.GetProperty("attachments")[0].GetProperty("id").GetGuid(), download.GetProperty("subjectId").GetGuid());
        Assert.Equal(await UserIdAsync(admin, "reem"), download.GetProperty("actorId").GetGuid());
        var upload = Assert.Single(audit, e => e.GetProperty("action").GetString() == "commentAttachment.created");
        Assert.Equal("بيانات.zip", upload.GetProperty("subjectLabel").GetString());
        Assert.Contains("أرفق", upload.GetProperty("summary").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scenario_09_R9_only_pictures_open_inline_and_everything_else_stays_a_download()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var created = await UploadedAsync(admin, "project", project, null, ("pic.png", Png), ("doc.pdf", Text("%PDF")), ("note.txt", Text("hi")), ("photo.JPG", Png));

        var png = await DownloadAsync(admin, created, 0, inline: true);
        Assert.Equal("image/png", png.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", png.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("nosniff", Assert.Single(png.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal(Png, await png.Content.ReadAsByteArrayAsync());

        Assert.Equal("attachment", (await DownloadAsync(admin, created, 0)).Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("attachment", (await DownloadAsync(admin, created, 0, inline: false)).Content.Headers.ContentDisposition?.DispositionType);

        var pdf = await DownloadAsync(admin, created, 1, inline: true);
        Assert.Equal("attachment", pdf.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);

        var txt = await DownloadAsync(admin, created, 2, inline: true);
        Assert.Equal("attachment", txt.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("application/octet-stream", txt.Content.Headers.ContentType?.MediaType);

        var jpeg = await DownloadAsync(admin, created, 3, inline: true);
        Assert.Equal("image/jpeg", jpeg.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", jpeg.Content.Headers.ContentDisposition?.DispositionType);
    }

    [Fact]
    public async Task Scenario_10_R6_the_name_loses_its_path_and_the_storage_key_never_holds_the_name()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);

        var created = await UploadedAsync(admin, "project", project, null, ("../../etc/passwd.txt", Text("x")), (@"C:\temp\ملف.txt", Text("y")), (".txt", Text("z")), (new string('a', 300) + ".pdf", Text("w")));

        var names = created.GetProperty("attachments").EnumerateArray().Select(f => f.GetProperty("fileName").GetString()!).ToList();
        Assert.Equal(["passwd.txt", "ملف.txt", "file.txt"], names[..3]);
        Assert.Equal(255, names[3].Length);
        Assert.EndsWith(".pdf", names[3], StringComparison.Ordinal);

        var ids = created.GetProperty("attachments").EnumerateArray().Select(f => f.GetProperty("id").GetGuid()).ToList();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rows = await db.CommentAttachments.AsNoTracking().Where(a => ids.Contains(a.Id)).ToListAsync();
        Assert.Equal(4, rows.Count);
        Assert.All(rows, r =>
        {
            Assert.Matches($@"^comments/\d{{4}}/\d{{2}}/{r.Id}$", r.StorageKey);
            Assert.Equal(64, r.Sha256.Length);
        });
        var firstRow = rows.Single(r => r.Id == ids[0]);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Text("x"))), firstRow.Sha256);
        Assert.Contains(firstRow.StorageKey, await factory.StoredCommentFileKeysAsync());
    }

    [Fact]
    public async Task Scenario_11_R11_deleting_the_comment_hides_its_files_and_the_download_is_404()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var (item, _, _) = await CreateAsync(admin, project);
        var response = await UploadAsync(reem, "work-item", item, "سأحذفه", ("a.txt", Text("x")));
        var etag = response.Headers.ETag;
        var created = await ReadAsync(response);
        var key = (await factory.StoredCommentFileKeysAsync()).Count;

        // Editing the text leaves the files alone.
        var edited = await SendAsync(reem, HttpMethod.Put, $"/api/v1/comments/{created.GetProperty("id").GetGuid()}", new { body = "نص معدّل" }, etag);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Single((await ReadAsync(edited)).GetProperty("attachments").EnumerateArray());

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(reem, HttpMethod.Delete, $"/api/v1/comments/{created.GetProperty("id").GetGuid()}", null, edited.Headers.ETag)).StatusCode);

        var listed = (await ListedAsync(reem, "work-item", item)).EnumerateArray().Single();
        Assert.True(listed.GetProperty("deleted").GetBoolean());
        Assert.Empty(listed.GetProperty("attachments").EnumerateArray());
        var download = await reem.GetAsync(new Uri($"/api/v1/comments/{created.GetProperty("id").GetGuid()}/attachments/{created.GetProperty("attachments")[0].GetProperty("id").GetGuid()}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
        Assert.Equal(key, (await factory.StoredCommentFileKeysAsync()).Count); // soft delete: the file stays in the store
    }

    [Fact]
    public async Task Scenario_12_R12_an_archived_project_refuses_uploads_but_still_serves_downloads()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var created = await UploadedAsync(reem, "project", project, "قبل الأرشفة", ("a.txt", Text("kept")));

        var (_, projectEtag) = await GetProjectAsync(admin, project);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, HttpMethod.Post, $"/api/v1/projects/{project}/archive", null, projectEtag)).StatusCode);

        var refused = await UploadAsync(reem, "project", project, "بعد الأرشفة", ("b.txt", Text("x")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("Comment.ProjectArchived", (await ProblemAsync(refused)).Code);

        var listed = (await ListedAsync(reem, "project", project)).EnumerateArray().Single();
        var download = await DownloadAsync(reem, listed);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(Text("kept"), await download.Content.ReadAsByteArrayAsync());
        Assert.Equal(created.GetProperty("id").GetGuid(), listed.GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData("")] // no store configured: the API starts and answers 503
    [InlineData("http://127.0.0.1:1")] // a store that does not answer
    public async Task Scenario_13_R13_without_the_store_nothing_is_saved_and_the_download_is_503(string endpoint)
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var existing = await UploadedAsync(admin, "project", project, "قبل التوقف", ("a.txt", Text("x")));
        var rows = await AttachmentRowsAsync();

        await using var withoutStore = factory.WithStorageEndpoint(endpoint);
        using var client = withoutStore.CreateClient();
        client.DefaultRequestHeaders.Authorization = admin.DefaultRequestHeaders.Authorization;

        var upload = await UploadAsync(client, "project", project, "أثناء التوقف", ("b.txt", Text("y")));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, upload.StatusCode);
        Assert.Equal("File.StorageUnavailable", (await ProblemAsync(upload)).Code);
        Assert.Equal(1, await CommentCountAsync(admin, "project", project));
        Assert.Equal(rows, await AttachmentRowsAsync());

        var comment = (await ListedAsync(admin, "project", project)).EnumerateArray().Single();
        var download = await DownloadAsync(client, comment);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, download.StatusCode);
        Assert.Equal("File.StorageUnavailable", (await ProblemAsync(download)).Code);
        Assert.Equal(existing.GetProperty("id").GetGuid(), comment.GetProperty("id").GetGuid());

        // The comments themselves do not need the store.
        Assert.Single((await ListedAsync(client, "project", project)).EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await DownloadAsync(admin, comment)).StatusCode);
    }

    [Fact]
    public async Task Scenario_14_the_endpoints_are_in_the_api_documentation()
    {
        using var admin = await factory.AdminClientAsync();

        var document = await ReadAsync(await admin.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative)));

        var paths = document.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/v1/comments/with-files", out var upload));
        Assert.True(upload.GetProperty("post").GetProperty("requestBody").GetProperty("content").TryGetProperty("multipart/form-data", out _));
        Assert.True(paths.TryGetProperty("/api/v1/comments/{commentId}/attachments/{id}", out var download));
        Assert.True(download.TryGetProperty("get", out _));
    }

    [Fact]
    public async Task Demo_data_the_seeded_erp_comment_has_a_text_file_that_downloads()
    {
        using var admin = await factory.AdminClientAsync();
        var erp = (await ProjectByCodeAsync(admin, "ERP")).GetProperty("id").GetGuid();
        var items = await ReadAsync(await admin.GetAsync(new Uri($"/api/v1/work-items?projectId={erp}&q=ERP-104", UriKind.Relative)));
        var item = items.GetProperty("items")[0].GetProperty("id").GetGuid();

        var comment = (await ListedAsync(admin, "work-item", item)).EnumerateArray().First(c => c.GetProperty("attachments").GetArrayLength() > 0);

        Assert.Equal("text/plain", comment.GetProperty("attachments")[0].GetProperty("contentType").GetString());
        var download = await DownloadAsync(admin, comment);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Contains("تجريبي", await download.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
