using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ipm.Domain.Organization;
using Ipm.IntegrationTests.Infrastructure;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Organization.DepartmentApi;
using static Ipm.IntegrationTests.Organization.StructureApi;

namespace Ipm.IntegrationTests.Organization;

/// <summary>Scenarios 1 to 3 of docs/modules/13-department-structure.md (R1 to R3, R5, R6, R12, R14): the folders of a department.</summary>
[Collection(ApiCollection.Name)]
public sealed class StructureFoldersTests(ApiFactory factory)
{
    [Fact]
    public async Task Scenario_1_folders_are_created_listed_and_renamed_by_the_rules()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);

        var created = await PostFolderAsync(admin, department, "  Firmware  ");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var rootBody = await ReadAsync(created);
        var root = rootBody.GetProperty("id").GetGuid();
        Assert.Equal("Firmware", rootBody.GetProperty("name").GetString());
        Assert.Equal(department, rootBody.GetProperty("departmentId").GetGuid());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, rootBody.GetProperty("parentId").ValueKind);
        Assert.NotNull(created.Headers.ETag);
        Assert.NotNull(created.Headers.Location);
        var (child, _, _) = await CreateFolderAsync(admin, department, "Build", root);

        // R2: a duplicate between siblings, whatever the case, the roots too.
        foreach (var (name, parent) in new (string, Guid?)[] { ("FIRMWARE", null), ("firmware ", null), ("BUILD", root) })
        {
            var duplicate = await PostFolderAsync(admin, department, name, parent);
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
            Assert.Equal("DepartmentFolder.NameTaken", (await ProblemAsync(duplicate)).Code);
        }

        // The same name under another parent, or in another department, is fine.
        var (other, _, _) = await CreateFolderAsync(admin, department, "Manuals");
        await CreateFolderAsync(admin, department, "Build", other);
        var (otherDepartment, _, _) = await CreateDepartmentAsync(admin);
        await CreateFolderAsync(admin, otherDepartment, "Firmware");

        // R1: the name.
        foreach (var bad in new[] { "a/b", @"a\b", "..", ".", "   ", "", "a\tb", new string('x', DepartmentFolder.NameMaxLength + 1) })
        {
            var invalid = await PostFolderAsync(admin, department, bad);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal("DepartmentFolder.InvalidName", (await ProblemAsync(invalid)).Code);
        }

        await CreateFolderAsync(admin, department, new string('y', DepartmentFolder.NameMaxLength));

        // R3: the parent of the department, not deleted; at most 10 levels.
        var foreign = await PostFolderAsync(admin, otherDepartment, "x", child);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal("DepartmentFolder.NotFound", (await ProblemAsync(foreign)).Code);
        Assert.Equal(HttpStatusCode.NotFound, (await PostFolderAsync(admin, department, "x", Guid.NewGuid())).StatusCode);

        var chain = root;
        for (var level = 1; level < DepartmentFolder.MaxDepth - 1; level++)
        {
            // "Firmware" is level 1: L1 is level 2 and L8 level 9, and "Deepest" below is level 10.
            chain = (await CreateFolderAsync(admin, department, $"L{level}", chain)).Id;
        }

        chain = (await CreateFolderAsync(admin, department, "Deepest", chain)).Id;
        var tooDeep = await PostFolderAsync(admin, department, "Eleven", chain);
        Assert.Equal(HttpStatusCode.BadRequest, tooDeep.StatusCode);
        Assert.Equal("DepartmentFolder.TooDeep", (await ProblemAsync(tooDeep)).Code);

        // R13: the flat list, by name, with the direct file count and the version.
        var list = await FoldersAsync(admin, department);
        var names = list.Select(f => f.GetProperty("name").GetString()!).ToList();
        Assert.Equal(names.Order(StringComparer.OrdinalIgnoreCase), names);
        Assert.All(list, f => Assert.Equal(0, f.GetProperty("fileCount").GetInt32()));
        Assert.All(list, f => Assert.True(f.TryGetProperty("version", out _)));
        Assert.Equal(DepartmentFolder.MaxDepth + 4, list.Count);

        // R6: rename needs the current ETag.
        var folder = list.Single(f => f.GetProperty("id").GetGuid() == child);
        var etag = new EntityTagHeaderValue($"\"{folder.GetProperty("version").GetUInt32()}\"");
        var missing = await SendAsync(admin, HttpMethod.Put, $"/api/v1/department-folders/{child}", new { name = "Release" }, null);
        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
        var renamed = await SendAsync(admin, HttpMethod.Put, $"/api/v1/department-folders/{child}", new { name = "Release" }, etag);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.NotEqual(etag, renamed.Headers.ETag);
        Assert.Equal("Release", (await ReadAsync(renamed)).GetProperty("name").GetString());

        var stale = await SendAsync(admin, HttpMethod.Put, $"/api/v1/department-folders/{child}", new { name = "Again" }, etag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("Concurrency.StaleVersion", (await ProblemAsync(stale)).Code);

        // A rename goes through R1 and R2 too; a folder may change only the case of its own name.
        var otherEtag = await ETagOfAsync(admin, department, other);
        var taken = await SendAsync(admin, HttpMethod.Put, $"/api/v1/department-folders/{other}", new { name = "FIRMWARE" }, otherEtag);
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("DepartmentFolder.NameTaken", (await ProblemAsync(taken)).Code);
        var badName = await SendAsync(admin, HttpMethod.Put, $"/api/v1/department-folders/{other}", new { name = "a/b" }, otherEtag);
        Assert.Equal(HttpStatusCode.BadRequest, badName.StatusCode);
        Assert.Equal("DepartmentFolder.InvalidName", (await ProblemAsync(badName)).Code);
        var recased = await SendAsync(admin, HttpMethod.Put, $"/api/v1/department-folders/{other}", new { name = "MANUALS" }, otherEtag);
        Assert.Equal(HttpStatusCode.OK, recased.StatusCode);
        Assert.Equal("MANUALS", (await ReadAsync(recased)).GetProperty("name").GetString());

        var unknown = await SendAsync(admin, HttpMethod.Put, $"/api/v1/department-folders/{Guid.NewGuid()}", new { name = "x" }, etag);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("DepartmentFolder.NotFound", (await ProblemAsync(unknown)).Code);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Url($"/api/v1/departments/{Guid.NewGuid()}/folders"))).StatusCode);
    }

    [Fact]
    public async Task Scenario_2_deleting_a_folder_removes_everything_under_it_and_frees_the_name()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var (parent, parentEtag, _) = await CreateFolderAsync(admin, department, "Docs");
        var (first, _, _) = await CreateFolderAsync(admin, department, "One", parent);
        var (second, _, _) = await CreateFolderAsync(admin, department, "Two", parent);
        var (outside, _, _) = await CreateFolderAsync(admin, department, "Outside");

        await UploadedAsync(admin, parent, new Upload("a.bin", [1]));
        await UploadedAsync(admin, first, new Upload("b.bin", [2, 2]));
        await UploadedAsync(admin, second, new Upload("c.bin", [3, 3, 3]));
        await UploadedAsync(admin, outside, new Upload("d.bin", [4]));
        var keysBefore = await StoredKeysAsync(factory, $"departments/{department}/");
        Assert.Equal(4, keysBefore.Count);
        Assert.Equal(1, (await FoldersAsync(admin, department)).Single(f => f.GetProperty("id").GetGuid() == first).GetProperty("fileCount").GetInt32());

        var missing = await SendAsync(admin, HttpMethod.Delete, $"/api/v1/department-folders/{parent}", null, null);
        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);

        // The folder was read when it was created; renaming it since makes that ETag stale.
        var renamed = await SendAsync(admin, HttpMethod.Put, $"/api/v1/department-folders/{parent}", new { name = "Docs2" }, parentEtag);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        var stale = await SendAsync(admin, HttpMethod.Delete, $"/api/v1/department-folders/{parent}", null, parentEtag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);

        var deleted = await SendAsync(admin, HttpMethod.Delete, $"/api/v1/department-folders/{parent}", null, renamed.Headers.ETag);
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        var counts = await ReadAsync(deleted);
        Assert.Equal(3, counts.GetProperty("folders").GetInt32());
        Assert.Equal(3, counts.GetProperty("files").GetInt32());

        // The list no longer shows them, they cannot be reached, and nothing changed in the file store.
        Assert.Equal(["Outside"], Paths(await FoldersAsync(admin, department)));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Url($"/api/v1/department-folders/{first}/files"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(admin, second, new Upload("late.bin", [9]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(admin, HttpMethod.Delete, $"/api/v1/department-folders/{parent}", null, renamed.Headers.ETag)).StatusCode);
        Assert.Equal(keysBefore.Order(), (await StoredKeysAsync(factory, $"departments/{department}/")).Order());

        // The names are free again, and the department's folder count is only what is left.
        await CreateFolderAsync(admin, department, "Docs");
        await CreateFolderAsync(admin, department, "docs2");

        // R14: one audit event per folder and file of the deletion.
        var events = await ItemsAsync(admin, $"/api/v1/audit?action=departmentFolder.deleted&pageSize=200");
        Assert.Equal(3, events.Count(e => new[] { parent, first, second }.Contains(e.GetProperty("subjectId").GetGuid())));
        var fileEvents = await ItemsAsync(admin, "/api/v1/audit?action=departmentFile.deleted&pageSize=200");
        Assert.True(fileEvents.Count >= 3);
        Assert.Single(await ItemsAsync(admin, $"/api/v1/audit?subjectId={outside}&action=departmentFolder.created"));
    }

    [Fact]
    public async Task Scenario_3_a_zip_builds_the_tree_merges_into_it_and_is_rejected_whole_for_a_bad_name()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);

        // The sample Project Template.zip on an empty department: the same tree, 20 folders (the root "Project Template" included).
        var imported = await ImportAsync(admin, department, Zip(TemplateFolders));
        Assert.Equal(HttpStatusCode.OK, imported.StatusCode);
        var result = await ReadAsync(imported);
        Assert.Equal(20, result.GetProperty("created").GetInt32());
        Assert.Equal(0, result.GetProperty("existing").GetInt32());
        var paths = Paths(await FoldersAsync(admin, department));
        Assert.Equal(20, paths.Count);
        Assert.Equal([.. TemplateFolders.Select(p => p.TrimEnd('/')).Order(StringComparer.Ordinal)], paths);

        // Again: nothing new.
        var again = await ReadAsync(await ImportAsync(admin, department, Zip(TemplateFolders)));
        Assert.Equal(0, again.GetProperty("created").GetInt32());
        Assert.Equal(20, again.GetProperty("existing").GetInt32());
        Assert.Equal(20, (await FoldersAsync(admin, department)).Count);

        // The same names in other letter case merge into what is there.
        var merged = await ReadAsync(await ImportAsync(admin, department, Zip("PROJECT TEMPLATE/firmware/main fw/")));
        Assert.Equal(0, merged.GetProperty("created").GetInt32());
        Assert.Equal(3, merged.GetProperty("existing").GetInt32());

        // Files inside the zip are ignored, but their directories count; the target folder is the parent (here nothing is there yet).
        var (target, _, _) = await CreateFolderAsync(admin, department, "Target");
        var mixed = await ReadAsync(await ImportAsync(
            admin, department, Zip("Alpha/Beta/out.hex", "New/Deep/readme.txt", "root-file.txt", "__MACOSX/x/._y"), target));
        Assert.Equal(4, mixed.GetProperty("created").GetInt32());
        Assert.Equal(0, mixed.GetProperty("existing").GetInt32());
        var all = Paths(await FoldersAsync(admin, department));
        Assert.Contains("Target/Alpha/Beta", all);
        Assert.Contains("Target/New/Deep", all);
        Assert.DoesNotContain(all, p => p.Contains("__MACOSX", StringComparison.Ordinal) || p.Contains("readme", StringComparison.Ordinal) || p.Contains("out.hex", StringComparison.Ordinal));

        // A bad name rejects the whole import: nothing of it is added (R1, R3, R12).
        var (empty, _, _) = await CreateDepartmentAsync(admin);
        var tooLong = new string('x', DepartmentFolder.NameMaxLength + 1);
        foreach (var bad in new[] { Zip("Good/", tooLong + "/"), Zip("Good/", "Other/../Up/"), Zip("Good/", "A//B/"), Zip("Good/", "Ctl\u0001/") })
        {
            var rejected = await ImportAsync(admin, empty, bad);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            Assert.Equal("DepartmentFolder.ImportInvalid", (await ProblemAsync(rejected)).Code);
            Assert.Empty(await FoldersAsync(admin, empty));
        }

        // Not a zip, empty, too many folders, too deep, a parent of another department.
        foreach (var bad in new[] { new byte[] { 1, 2, 3, 4, 5 }, [], Zip([.. Enumerable.Range(0, 501).Select(i => $"F{i}/")]) })
        {
            var rejected = await ImportAsync(admin, empty, bad);
            Assert.True(rejected.StatusCode == HttpStatusCode.BadRequest, await rejected.Content.ReadAsStringAsync());
            Assert.Equal("DepartmentFolder.ImportInvalid", (await ProblemAsync(rejected)).Code);
        }

        var accepted = await ImportAsync(admin, empty, Zip([.. Enumerable.Range(0, 500).Select(i => $"F{i}/")]));
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(500, (await FoldersAsync(admin, empty)).Count);

        var (deep, _, _) = await CreateDepartmentAsync(admin);
        var tooDeep = await ImportAsync(admin, deep, Zip(string.Join('/', Enumerable.Range(1, DepartmentFolder.MaxDepth + 1).Select(i => $"d{i}")) + "/"));
        Assert.Equal(HttpStatusCode.BadRequest, tooDeep.StatusCode);
        Assert.Equal("DepartmentFolder.TooDeep", (await ProblemAsync(tooDeep)).Code);
        Assert.Empty(await FoldersAsync(admin, deep));
        var foreign = await ImportAsync(admin, deep, Zip("A/"), target);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ImportAsync(admin, Guid.NewGuid(), Zip("A/"))).StatusCode);
    }

    private static async Task<EntityTagHeaderValue> ETagOfAsync(HttpClient client, Guid department, Guid folder)
    {
        var item = (await FoldersAsync(client, department)).Single(f => f.GetProperty("id").GetGuid() == folder);
        return new EntityTagHeaderValue($"\"{item.GetProperty("version").GetUInt32()}\"");
    }
}
