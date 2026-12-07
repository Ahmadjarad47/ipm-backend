using System.Net;
using System.Security.Cryptography;
using Ipm.Application.Abstractions.Storage;
using Ipm.Domain.Organization;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Organization.DepartmentApi;
using static Ipm.IntegrationTests.Organization.StructureApi;

namespace Ipm.IntegrationTests.Organization;

/// <summary>Scenarios 4, 5 and 8 of docs/modules/13-department-structure.md (R7 to R10, R14): uploading, downloading and a file store that is down.</summary>
[Collection(ApiCollection.Name)]
public sealed class StructureFilesTests(ApiFactory factory)
{
    private static byte[] Bytes(int length, byte seed = 7) => [.. Enumerable.Range(0, length).Select(i => (byte)((i * 31) + seed))];

    [Fact]
    public async Task Scenario_4_files_are_stored_under_an_id_key_and_the_upload_is_all_or_nothing()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var (folder, _, _) = await CreateFolderAsync(admin, department, "Firmware");
        var prefix = $"departments/{department}/";

        // Two files, any extension: 201, and each object is in the store under departments/{department}/{id}, with no name or extension.
        var hex = Bytes(1500);
        var exe = Bytes(70_000, 3);
        var uploaded = await UploadedAsync(admin, folder, new Upload("main.hex", hex, "text/plain"), new Upload("setup.exe", exe, "application/x-msdownload"));
        Assert.Equal(2, uploaded.Count);
        Assert.Equal(["main.hex", "setup.exe"], uploaded.Select(f => f.GetProperty("fileName").GetString()));
        Assert.Equal([hex.Length, exe.Length], uploaded.Select(f => f.GetProperty("size").GetInt32()));
        Assert.Equal(["text/plain", "application/x-msdownload"], uploaded.Select(f => f.GetProperty("contentType").GetString()));
        Assert.All(uploaded, f => Assert.Equal(folder, f.GetProperty("folderId").GetGuid()));

        var keys = await StoredKeysAsync(factory, prefix);
        Assert.Equal(uploaded.Select(f => KeyOf(department, f)).Order(), keys.Order());
        var storage = factory.Services.GetRequiredService<IFileStorage>();
        await using (var stream = (await storage.OpenReadAsync(KeyOf(department, uploaded[0]), CancellationToken.None)).Value)
        {
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            Assert.Equal(hex, copy.ToArray());
        }

        // The list, newest first, with the uploader.
        var listed = await FilesAsync(admin, folder);
        Assert.Equal(2, listed.Count);
        Assert.All(listed, f => Assert.Equal("سارة العتيبي", f.GetProperty("uploadedByName").GetString()));
        Assert.Equal(2, (await FoldersAsync(admin, department)).Single().GetProperty("fileCount").GetInt32());

        // R9: a path is cut off the name, and the same name twice is allowed (each upload is a new row).
        var twice = await UploadedAsync(admin, folder, new Upload("../../x.bin", Bytes(10)), new Upload(@"C:\temp\x.bin", Bytes(11)), new Upload("main.hex", Bytes(12)));
        Assert.Equal(["x.bin", "x.bin", "main.hex"], twice.Select(f => f.GetProperty("fileName").GetString()));
        Assert.Equal(5, (await FilesAsync(admin, folder)).Count);
        Assert.Equal(2, (await FilesAsync(admin, folder)).Count(f => f.GetProperty("fileName").GetString() == "main.hex"));

        // R7: 11 files, an empty file, a missing file field.
        var before = (await StoredKeysAsync(factory, prefix)).Count;
        var tooMany = await UploadAsync(admin, folder, [.. Enumerable.Range(0, 11).Select(i => new Upload($"f{i}.bin", Bytes(5)))]);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal("DepartmentFile.TooMany", (await ProblemAsync(tooMany)).Code);
        await UploadedAsync(admin, folder, [.. Enumerable.Range(0, 10).Select(i => new Upload($"ten{i}.bin", Bytes(5)))]);

        var empty = await UploadAsync(admin, folder, new Upload("empty.bin", []));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        var emptyProblem = await ProblemAsync(empty);
        Assert.Equal("DepartmentFile.Empty", emptyProblem.Code);
        Assert.Contains("empty.bin", emptyProblem.Root.GetProperty("detail").GetString(), StringComparison.Ordinal);

        // R8: a good file next to an empty one stores nothing at all, neither a row nor an object.
        var rows = (await FilesAsync(admin, folder)).Count;
        var objects = (await StoredKeysAsync(factory, prefix)).Count;
        var mixed = await UploadAsync(admin, folder, new Upload("good.bin", Bytes(20)), new Upload("empty.bin", []));
        Assert.Equal(HttpStatusCode.BadRequest, mixed.StatusCode);
        Assert.Equal(rows, (await FilesAsync(admin, folder)).Count);
        Assert.Equal(objects, (await StoredKeysAsync(factory, prefix)).Count);
        Assert.True(objects >= before + 10);

        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(admin, Guid.NewGuid(), new Upload("a.bin", Bytes(5)))).StatusCode);
        var none = await UploadAsync(admin, folder);
        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
    }

    [Fact]
    public async Task R7_a_file_over_the_limit_is_refused_by_name_and_nothing_is_stored()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var (folder, _, _) = await CreateFolderAsync(admin, department, "Big");

        await using var small = factory.WithWebHostBuilder(builder => builder.UseSetting("Storage:MaxFileMb", "1"));
        using var client = SameUserOn(admin, small.CreateClient());

        var refused = await UploadAsync(client, folder, new Upload("fits.bin", Bytes(1000)), new Upload("huge.iso", Bytes((2 * 1024 * 1024) + 1)));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var problem = await ProblemAsync(refused);
        Assert.Equal("DepartmentFile.TooLarge", problem.Code);
        var detail = problem.Root.GetProperty("detail").GetString()!;
        Assert.Contains("huge.iso", detail, StringComparison.Ordinal);
        Assert.Contains("1 ", detail, StringComparison.Ordinal);
        Assert.Empty(await FilesAsync(admin, folder));
        Assert.Empty(await StoredKeysAsync(factory, $"departments/{department}/"));

        // The limit itself is fine.
        var exact = await UploadAsync(client, folder, new Upload("exact.bin", Bytes(1024 * 1024)));
        Assert.Equal(HttpStatusCode.Created, exact.StatusCode);
    }

    [Fact]
    public async Task Scenario_5_the_link_downloads_the_same_bytes_as_an_attachment_and_is_audited()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var (folder, _, _) = await CreateFolderAsync(admin, department, "Release");
        var content = Bytes(200_000, 11);
        const string name = "firmware v1.2 (تقرير).hex";
        var file = (await UploadedAsync(admin, folder, new Upload(name, content, "text/html")))[0];
        var fileId = file.GetProperty("id").GetGuid();

        var started = DateTimeOffset.UtcNow;
        var response = await admin.GetAsync(Url($"/api/v1/department-files/{fileId}/link"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var link = await ReadAsync(response);
        var expires = link.GetProperty("expiresAt").GetDateTimeOffset();
        Assert.InRange(expires - started, TimeSpan.FromMinutes(4.5), TimeSpan.FromMinutes(5.5));

        // The link goes to the store itself, signed and short lived, and carries the attachment name and type.
        var url = new Uri(link.GetProperty("url").GetString()!);
        Assert.Contains("X-Amz-Signature", url.Query, StringComparison.Ordinal);
        Assert.Contains("response-content-disposition", url.Query, StringComparison.Ordinal);
        Assert.Contains("response-content-type=application%2Foctet-stream", url.Query, StringComparison.Ordinal);

        using var plain = new HttpClient();
        using var download = await plain.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(content, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal(SHA256.HashData(content), SHA256.HashData(await download.Content.ReadAsByteArrayAsync()));
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(name, download.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("application/octet-stream", download.Content.Headers.ContentType?.MediaType);

        // R10, R14: each link handed out is an audit event, with the user, the department and the file.
        var events = await ItemsAsync(admin, $"/api/v1/audit?subjectId={fileId}&action=departmentFile.downloaded");
        var logged = Assert.Single(events);
        Assert.Equal("departmentFile", logged.GetProperty("subjectType").GetString());
        Assert.Equal(name, logged.GetProperty("subjectLabel").GetString());
        Assert.NotEqual(default, logged.GetProperty("actorId").GetGuid());

        await admin.GetAsync(Url($"/api/v1/department-files/{fileId}/link"));
        Assert.Equal(2, (await ItemsAsync(admin, $"/api/v1/audit?subjectId={fileId}&action=departmentFile.downloaded")).Count);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Url($"/api/v1/department-files/{Guid.NewGuid()}/link"))).StatusCode);

        // A deleted file has no link, and its object stays in the store.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Url($"/api/v1/department-files/{fileId}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Url($"/api/v1/department-files/{fileId}/link"))).StatusCode);
        Assert.Contains(KeyOf(department, file), await StoredKeysAsync(factory, $"departments/{department}/"));
        var uploads = await ItemsAsync(admin, $"/api/v1/audit?subjectId={fileId}&action=departmentFile.uploaded");
        Assert.Single(uploads);
        Assert.Single(await ItemsAsync(admin, $"/api/v1/audit?subjectId={fileId}&action=departmentFile.deleted"));
    }

    [Fact]
    public async Task Scenario_8_a_file_store_that_is_down_answers_503_and_leaves_no_orphan_rows()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var (folder, _, _) = await CreateFolderAsync(admin, department, "Docs");
        var stored = (await UploadedAsync(admin, folder, new Upload("kept.bin", Bytes(100))))[0];

        // Not reachable (and a store that is not configured answers the same).
        foreach (var endpoint in new[] { "http://127.0.0.1:1", string.Empty })
        {
            await using var down = factory.WithStorageEndpoint(endpoint);
            using var client = SameUserOn(admin, down.CreateClient());

            var upload = await UploadAsync(client, folder, new Upload("a.bin", Bytes(10)), new Upload("b.bin", Bytes(10)));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, upload.StatusCode);
            Assert.Equal("FileStorage.Unavailable", (await ProblemAsync(upload)).Code);

            var link = await client.GetAsync(Url($"/api/v1/department-files/{stored.GetProperty("id").GetGuid()}/link"));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, link.StatusCode);
            Assert.Equal("FileStorage.Unavailable", (await ProblemAsync(link)).Code);

            // The tree and the list still work: they are only the database.
            Assert.Single(await FilesAsync(client, folder));
        }

        Assert.Equal(["kept.bin"], (await FilesAsync(admin, folder)).Select(f => f.GetProperty("fileName").GetString()));
        Assert.Single(await StoredKeysAsync(factory, $"departments/{department}/"));
    }

    [Fact]
    public async Task R8_an_upload_that_fails_halfway_removes_the_objects_it_already_stored()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var (folder, _, _) = await CreateFolderAsync(admin, department, "Docs");

        FlakyFileStorage? flaky = null;
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            var real = services.Single(d => d.ServiceType == typeof(IFileStorage));
            services.Remove(real);
            services.AddSingleton<IFileStorage>(sp =>
                flaky = new FlakyFileStorage((IFileStorage)ActivatorUtilities.CreateInstance(sp, real.ImplementationType!), failingPut: 3));
        }));
        using var client = SameUserOn(admin, host.CreateClient());

        var upload = await UploadAsync(client, folder, new Upload("one.bin", Bytes(10)), new Upload("two.bin", Bytes(10)), new Upload("three.bin", Bytes(10)));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, upload.StatusCode);
        Assert.Equal("FileStorage.Unavailable", (await ProblemAsync(upload)).Code);

        Assert.NotNull(flaky);
        Assert.Equal(2, flaky.Put.Count);
        Assert.Equal(flaky.Put.Order(), flaky.Deleted.Order());
        Assert.Empty(await FilesAsync(admin, folder));
        Assert.Empty(await StoredKeysAsync(factory, $"departments/{department}/"));
    }
}
