using System.Net;
using System.Net.Http.Json;
using Ipm.Domain.Identity;
using Ipm.IntegrationTests.Identity;
using Ipm.IntegrationTests.Infrastructure;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Organization.DepartmentApi;
using static Ipm.IntegrationTests.Organization.StructureApi;

namespace Ipm.IntegrationTests.Organization;

/// <summary>Scenarios 6 and 7 of docs/modules/13-department-structure.md (§3, R4, R11): who may do what, and an inactive department.</summary>
[Collection(ApiCollection.Name)]
public sealed class StructurePermissionsTests(ApiFactory factory)
{
    private static readonly byte[] Content = [1, 2, 3, 4];

    /// <summary>A member of the department with the built-in staff role (it holds structure.upload) and the right to see their department.</summary>
    private async Task<TestUser> StaffAsync(HttpClient admin, Guid department)
    {
        var view = (await CreateRoleAsync(admin, Unique("view"), RoleScope.System, [Permissions.DepartmentsView])).Id;
        var user = await ReadyUserAsync(factory, admin, "staff", await RoleIdAsync(admin, "staff"), view);
        await MoveToAsync(admin, user.Id, department);
        return user;
    }

    [Fact]
    public async Task Scenario_6_viewing_follows_the_department_and_uploading_follows_the_two_keys()
    {
        using var admin = await factory.AdminClientAsync();
        var (a, _, _) = await CreateDepartmentAsync(admin);
        var (b, _, _) = await CreateDepartmentAsync(admin);
        var (folderA, _, _) = await CreateFolderAsync(admin, a, "Docs");
        var (folderB, _, _) = await CreateFolderAsync(admin, b, "Docs");
        var fileA = (await UploadedAsync(admin, folderA, new Upload("a.bin", Content)))[0].GetProperty("id").GetGuid();

        // A member of another department with departments.view only: no tree, no files, no link (403).
        var outsider = (await UserWithAsync(factory, admin, b, Permissions.DepartmentsView, Permissions.StructureUpload)).Client;
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync(Url($"/api/v1/departments/{a}/folders"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync(Url($"/api/v1/department-folders/{folderA}/files"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync(Url($"/api/v1/department-files/{fileA}/link"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await outsider.GetAsync(Url($"/api/v1/departments/{b}/folders"))).StatusCode);

        // staff uploads to their own department and gets 403 on another; they cannot add or import folders.
        var staff = await StaffAsync(admin, a);
        Assert.Equal(HttpStatusCode.OK, (await staff.Client.GetAsync(Url($"/api/v1/departments/{a}/folders"))).StatusCode);
        var own = await UploadedAsync(staff.Client, folderA, new Upload("mine.bin", Content));
        Assert.Equal(staff.Id, own[0].GetProperty("uploadedBy").GetGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(staff.Client, folderB, new Upload("x.bin", Content))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostFolderAsync(staff.Client, a, "New")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ImportAsync(staff.Client, a, Zip("X/"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(staff.Client, HttpMethod.Put, $"/api/v1/department-folders/{folderA}", new { name = "Z" }, new System.Net.Http.Headers.EntityTagHeaderValue("\"1\""))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(staff.Client, HttpMethod.Delete, $"/api/v1/department-folders/{folderA}", null, new System.Net.Http.Headers.EntityTagHeaderValue("\"1\""))).StatusCode);
        Assert.Single(await FoldersAsync(admin, a));

        // R11: the uploader deletes their file, not somebody else's; the manager deletes any.
        var colleague = await StaffAsync(admin, a);
        var mineId = own[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await colleague.Client.DeleteAsync(Url($"/api/v1/department-files/{mineId}"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.DeleteAsync(Url($"/api/v1/department-files/{fileA}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await staff.Client.DeleteAsync(Url($"/api/v1/department-files/{mineId}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await staff.Client.DeleteAsync(Url($"/api/v1/department-files/{mineId}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Url($"/api/v1/department-files/{fileA}"))).StatusCode);
        Assert.Empty(await FilesAsync(admin, folderA));

        // They lose both once they leave the department.
        var later = await UploadedAsync(staff.Client, folderA, new Upload("later.bin", Content));
        await MoveToAsync(admin, staff.Id, b);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.DeleteAsync(Url($"/api/v1/department-files/{later[0].GetProperty("id").GetGuid()}"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(staff.Client, folderA, new Upload("again.bin", Content))).StatusCode);

        // structure.manage uploads to any department it can see, and manages the tree; without a view of the department it is not enough.
        var manager = await UserWithAsync(
            factory, admin, null, Permissions.StructureManage, Permissions.DepartmentsViewAll);
        var managed = await UploadedAsync(manager.Client, folderB, new Upload("managed.bin", Content));
        Assert.Equal(HttpStatusCode.Created, (await PostFolderAsync(manager.Client, b, "Managed")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await manager.Client.DeleteAsync(Url($"/api/v1/department-files/{managed[0].GetProperty("id").GetGuid()}"))).StatusCode);

        var blind = await UserWithAsync(factory, admin, null, Permissions.StructureManage);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(blind.Client, folderB, new Upload("x.bin", Content))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostFolderAsync(blind.Client, b, "Blind")).StatusCode);

        // A user without any of the keys gets 403 on the manage routes and on upload; an anonymous caller 401.
        var nobody = await UserWithAsync(factory, admin, a);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostFolderAsync(nobody.Client, a, "x")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(nobody.Client, folderA, new Upload("x.bin", Content))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nobody.Client.GetAsync(Url($"/api/v1/departments/{a}/folders"))).StatusCode);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url($"/api/v1/departments/{a}/folders"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(anonymous, folderA, new Upload("x.bin", Content))).StatusCode);
    }

    [Fact]
    public async Task Scenario_7_an_inactive_department_structure_is_read_only()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, etag) = await CreateDepartmentAsync(admin);
        var (folder, folderEtag, _) = await CreateFolderAsync(admin, department, "Docs");
        var file = (await UploadedAsync(admin, folder, new Upload("a.bin", Content)))[0].GetProperty("id").GetGuid();

        var deactivated = await SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{department}/deactivate", null, etag);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);

        // Reading and the link still work.
        Assert.Single(await FoldersAsync(admin, department));
        Assert.Single(await FilesAsync(admin, folder));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(Url($"/api/v1/department-files/{file}/link"))).StatusCode);

        // Anything that writes is 409 Department.Inactive.
        var writes = new Dictionary<string, HttpResponseMessage>
        {
            ["create"] = await PostFolderAsync(admin, department, "New"),
            ["import"] = await ImportAsync(admin, department, Zip("Imported/")),
            ["rename"] = await SendAsync(admin, HttpMethod.Put, $"/api/v1/department-folders/{folder}", new { name = "Renamed" }, folderEtag),
            ["delete folder"] = await SendAsync(admin, HttpMethod.Delete, $"/api/v1/department-folders/{folder}", null, folderEtag),
            ["upload"] = await UploadAsync(admin, folder, new Upload("b.bin", Content)),
            ["delete file"] = await admin.DeleteAsync(Url($"/api/v1/department-files/{file}")),
        };
        foreach (var (what, response) in writes)
        {
            Assert.True(response.StatusCode == HttpStatusCode.Conflict, $"{what}: {response.StatusCode}");
            Assert.Equal("Department.Inactive", (await ProblemAsync(response)).Code);
        }

        Assert.Equal(["Docs"], Paths(await FoldersAsync(admin, department)));
        Assert.Single(await FilesAsync(admin, folder));

        // Active again: the same calls work.
        var (current, currentEtag) = await GetAsync(admin, $"/api/v1/departments/{department}");
        Assert.False(current.GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{department}/activate", null, currentEtag)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostFolderAsync(admin, department, "New")).StatusCode);
    }
}
