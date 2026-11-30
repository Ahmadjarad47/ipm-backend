using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Ipm.Infrastructure.Persistence;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Organization.DepartmentApi;

namespace Ipm.IntegrationTests.Organization;

/// <summary>Scenarios 1 and 7 of docs/modules/12-departments.md (R2, R3, R4, R14): the departments themselves and who may see them.</summary>
[Collection(ApiCollection.Name)]
public sealed class DepartmentsTests(ApiFactory factory)
{
    private static readonly Uri Departments = new("/api/v1/departments", UriKind.Relative);

    [Fact]
    public async Task A_department_is_created_read_listed_and_updated_with_its_version()
    {
        using var admin = await factory.AdminClientAsync();
        var name = Unique("Dept");

        var response = await admin.PostAsJsonAsync(Departments, new { name = $"  {name}  " });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync(response);
        var id = created.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/departments/{id}", response.Headers.Location!.OriginalString);
        Assert.Equal(name, created.GetProperty("name").GetString());
        Assert.Equal(string.Empty, created.GetProperty("description").GetString());
        Assert.True(created.GetProperty("isActive").GetBoolean());
        Assert.False(created.GetProperty("isDefault").GetBoolean());
        Assert.Equal(0, created.GetProperty("activeMemberCount").GetInt32());
        Assert.NotEqual(default, created.GetProperty("createdAt").GetDateTimeOffset());

        var (read, etag) = await GetAsync(admin, $"/api/v1/departments/{id}");
        Assert.Equal(response.Headers.ETag, etag);
        Assert.Equal($"\"{read.GetProperty("version").GetUInt32()}\"", etag.Tag);

        await NewMemberAsync(admin, id);
        var listed = Assert.Single(await ItemsAsync(admin, $"/api/v1/departments?q={name.ToUpperInvariant()}"));
        Assert.Equal(id, listed.GetProperty("id").GetGuid());
        Assert.Equal(1, listed.GetProperty("activeMemberCount").GetInt32());
        Assert.Empty(await ItemsAsync(admin, $"/api/v1/departments?q={name}&active=false"));
        Assert.Single(await ItemsAsync(admin, $"/api/v1/departments?q={name}&active=true"));

        var body = new { name = name + "x", description = "وصف جديد" };
        var missing = await SendAsync(admin, HttpMethod.Put, $"/api/v1/departments/{id}", body, null);
        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
        var updated = await SendAsync(admin, HttpMethod.Put, $"/api/v1/departments/{id}", body, etag);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.NotEqual(etag, updated.Headers.ETag);
        var after = await ReadAsync(updated);
        Assert.Equal("وصف جديد", after.GetProperty("description").GetString());
        Assert.Equal(1, after.GetProperty("activeMemberCount").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, after.GetProperty("updatedAt").ValueKind);

        var stale = await SendAsync(admin, HttpMethod.Put, $"/api/v1/departments/{id}", body, etag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("Concurrency.StaleVersion", (await ProblemAsync(stale)).Code);

        foreach (var action in new[] { "deactivate", "activate" })
        {
            var without = await SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{id}/{action}", null, null);
            Assert.Equal(HttpStatusCode.PreconditionRequired, without.StatusCode);
            var old = await SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{id}/{action}", null, etag);
            Assert.Equal(HttpStatusCode.PreconditionFailed, old.StatusCode);
        }

        var unknown = await SendAsync(admin, HttpMethod.Put, $"/api/v1/departments/{Guid.NewGuid()}", body, etag);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("Department.NotFound", (await ProblemAsync(unknown)).Code);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(admin, $"/api/v1/departments/{Guid.NewGuid()}"));
        var gone = await SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{Guid.NewGuid()}/deactivate", null, etag);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task R2_names_are_unique_whatever_their_case_and_the_fields_are_validated()
    {
        using var admin = await factory.AdminClientAsync();
        var (_, name, _) = await CreateDepartmentAsync(admin, Unique("Unique"));
        var (other, _, etag) = await CreateDepartmentAsync(admin);

        var duplicate = await admin.PostAsJsonAsync(Departments, new { name = $" {name.ToUpperInvariant()} " });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("Department.NameTaken", (await ProblemAsync(duplicate)).Code);

        var renamed = await SendAsync(admin, HttpMethod.Put, $"/api/v1/departments/{other}", new { name = name.ToLowerInvariant() }, etag);
        Assert.Equal(HttpStatusCode.Conflict, renamed.StatusCode);
        Assert.Equal("Department.NameTaken", (await ProblemAsync(renamed)).Code);

        // A department keeps its own name, in another case too.
        var (current, currentEtag) = await GetAsync(admin, $"/api/v1/departments/{other}");
        var recased = await SendAsync(
            admin, HttpMethod.Put, $"/api/v1/departments/{other}", new { name = current.GetProperty("name").GetString()!.ToUpperInvariant() }, currentEtag);
        Assert.Equal(HttpStatusCode.OK, recased.StatusCode);

        foreach (var body in new object[]
                 {
                     new { name = "   " }, new { name = new string('x', Department.NameMaxLength + 1) },
                     new { name = Unique("long"), description = new string('x', Department.DescriptionMaxLength + 1) },
                 })
        {
            var invalid = await admin.PostAsJsonAsync(Departments, body);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal("Validation.Failed", (await ProblemAsync(invalid)).Code);
        }
    }

    [Fact]
    public async Task R3_R4_deactivation_is_refused_while_active_users_belong_and_an_inactive_department_takes_nobody()
    {
        using var admin = await factory.AdminClientAsync();

        var (_, defaultEtag) = await GetAsync(admin, $"/api/v1/departments/{Department.DefaultId}");
        var refused = await SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{Department.DefaultId}/deactivate", null, defaultEtag);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Department.DefaultCannotBeDeactivated", (await ProblemAsync(refused)).Code);

        var (id, _, etag) = await CreateDepartmentAsync(admin);
        var first = await NewMemberAsync(admin, id);
        var second = await NewMemberAsync(admin, id);

        var busy = await SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{id}/deactivate", null, etag);
        Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode);
        var problem = await ProblemAsync(busy);
        Assert.Equal("Department.HasActiveMembers", problem.Code);
        Assert.Contains("2", problem.Root.GetProperty("detail").GetString(), StringComparison.Ordinal);

        // An inactive user does not keep the department open; the other one leaves.
        var (_, firstEtag) = await GetAsync(admin, $"/api/v1/users/{first}");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, HttpMethod.Post, $"/api/v1/users/{first}/deactivate", null, firstEtag)).StatusCode);
        await MoveToAsync(admin, second, Department.DefaultId);

        var deactivated = await SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{id}/deactivate", null, etag);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        Assert.False((await ReadAsync(deactivated)).GetProperty("isActive").GetBoolean());

        var joined = await PostUserAsync(admin, Unique("late"), id);
        Assert.Equal(HttpStatusCode.Conflict, joined.StatusCode);
        Assert.Equal("Department.Inactive", (await ProblemAsync(joined)).Code);
        var moved = await TransferAsync(admin, second, id);
        Assert.Equal(HttpStatusCode.Conflict, moved.StatusCode);
        Assert.Equal("Department.Inactive", (await ProblemAsync(moved)).Code);

        // The inactive user who stayed cannot become active inside it (that would leave an active user in an inactive department).
        var (_, inactiveEtag) = await GetAsync(admin, $"/api/v1/users/{first}");
        var reactivated = await SendAsync(admin, HttpMethod.Post, $"/api/v1/users/{first}/activate", null, inactiveEtag);
        Assert.Equal(HttpStatusCode.Conflict, reactivated.StatusCode);
        Assert.Equal("Department.Inactive", (await ProblemAsync(reactivated)).Code);

        // Its profile can still be edited while it stays there, and its history stays readable.
        Assert.Equal(HttpStatusCode.OK, (await TransferAsync(admin, first, id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(admin, $"/api/v1/departments/{id}/members?includeFormer=true"));

        var activated = await SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{id}/activate", null, deactivated.Headers.ETag);
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        Assert.True((await ReadAsync(activated)).GetProperty("isActive").GetBoolean());
        var (_, again) = await GetAsync(admin, $"/api/v1/users/{first}");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, HttpMethod.Post, $"/api/v1/users/{first}/activate", null, again)).StatusCode);
    }

    [Fact]
    public async Task The_lookup_is_open_to_every_signed_in_user_and_everything_else_is_not()
    {
        using var admin = await factory.AdminClientAsync();
        var (id, name, etag) = await CreateDepartmentAsync(admin);
        var staff = await UserWithAsync(factory, admin, null);

        var lookup = (await GetPageAsync(staff.Client, "/api/v1/departments/lookup")).EnumerateArray().ToList();
        var mine = lookup.Single(d => d.GetProperty("id").GetGuid() == id);
        Assert.Equal(name, mine.GetProperty("name").GetString());
        Assert.True(mine.GetProperty("isActive").GetBoolean());
        Assert.False(mine.GetProperty("isDefault").GetBoolean());
        Assert.True(lookup.Single(d => d.GetProperty("id").GetGuid() == Department.DefaultId).GetProperty("isDefault").GetBoolean());

        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(anonymous, "/api/v1/departments/lookup"));

        foreach (var url in new[]
                 {
                     "/api/v1/departments", $"/api/v1/departments/{id}", $"/api/v1/departments/{Department.DefaultId}",
                     $"/api/v1/departments/{Department.DefaultId}/members",
                 })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(staff.Client, url));
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Client.PostAsJsonAsync(Departments, new { name = Unique("no") })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(staff.Client, HttpMethod.Put, $"/api/v1/departments/{id}", new { name = "x" }, etag)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(staff.Client, HttpMethod.Post, $"/api/v1/departments/{id}/deactivate", null, etag)).StatusCode);

        // R14: the refused reads are security events.
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await db.SecurityEvents.AnyAsync(e => e.UserId == staff.Id && e.Type == SecurityEventType.PermissionDenied));
    }

    [Fact]
    public async Task R14_view_covers_the_current_department_view_all_every_one_and_manage_only_the_departments_themselves()
    {
        using var admin = await factory.AdminClientAsync();
        var (own, _, _) = await CreateDepartmentAsync(admin);
        var (other, _, _) = await CreateDepartmentAsync(admin);
        var viewer = await UserWithAsync(factory, admin, own, Permissions.DepartmentsView);
        var overseer = await UserWithAsync(factory, admin, own, Permissions.DepartmentsViewAll);
        var manager = await UserWithAsync(factory, admin, own, Permissions.DepartmentsManage);

        var seen = await GetPageAsync(viewer.Client, "/api/v1/departments?pageSize=200");
        Assert.Equal(1, seen.GetProperty("total").GetInt32());
        Assert.Equal(own, seen.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(viewer.Client, $"/api/v1/departments/{own}"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(viewer.Client, $"/api/v1/departments/{own}/members"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(viewer.Client, $"/api/v1/departments/{other}"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(viewer.Client, $"/api/v1/departments/{other}/members"));

        foreach (var client in new[] { overseer.Client, manager.Client })
        {
            var all = await GetPageAsync(client, "/api/v1/departments?pageSize=200");
            var ids = all.GetProperty("items").EnumerateArray().Select(d => d.GetProperty("id").GetGuid()).ToList();
            Assert.Contains(own, ids);
            Assert.Contains(other, ids);
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(client, $"/api/v1/departments/{other}"));
        }

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(overseer.Client, $"/api/v1/departments/{other}/members"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(overseer.Client, $"/api/v1/departments/{Guid.NewGuid()}/members"));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(manager.Client, $"/api/v1/departments/{own}/members"));
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.Client.PostAsJsonAsync(Departments, new { name = Unique("no") })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await manager.Client.PostAsJsonAsync(Departments, new { name = Unique("yes") })).StatusCode);

        // "Your department" is the current one: after a transfer the old one is closed to you.
        await MoveToAsync(admin, viewer.Id, other);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(viewer.Client, $"/api/v1/departments/{own}/members"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(viewer.Client, $"/api/v1/departments/{other}/members"));
    }
}
