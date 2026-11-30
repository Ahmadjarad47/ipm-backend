using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ipm.Domain.Identity;
using Ipm.IntegrationTests.Identity;
using Ipm.IntegrationTests.Infrastructure;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;

namespace Ipm.IntegrationTests.Organization;

/// <summary>
/// Helpers that wrap the part 12 HTTP calls so the scenarios read like the spec. The database is shared by every test, so each scenario makes
/// its own departments and users and never moves a seeded one.
/// </summary>
internal static class DepartmentApi
{
    public static async Task<(Guid Id, string Name, EntityTagHeaderValue ETag)> CreateDepartmentAsync(HttpClient admin, string? name = null)
    {
        name ??= Unique("dept");
        var response = await admin.PostAsJsonAsync(new Uri("/api/v1/departments", UriKind.Relative), new { name, description = "وصف" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return ((await ReadAsync(response)).GetProperty("id").GetGuid(), name, response.Headers.ETag!);
    }

    public static Task<HttpResponseMessage> PostUserAsync(HttpClient admin, string username, Guid? departmentId) =>
        admin.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new
            {
                username, name = $"مستخدم {username}", email = $"{username}@test.example", title = "اختبار", systemRoleIds = Array.Empty<Guid>(),
                password = FirstPassword, departmentId,
            });

    /// <summary>A new user in the department (they never sign in).</summary>
    public static async Task<Guid> NewMemberAsync(HttpClient admin, Guid departmentId, string prefix = "member")
    {
        var response = await PostUserAsync(admin, Unique(prefix), departmentId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    /// <summary>The user update that keeps the profile and sends <paramref name="departmentId"/> (null: no department in the request).</summary>
    public static async Task<HttpResponseMessage> TransferAsync(HttpClient admin, Guid userId, Guid? departmentId)
    {
        var (user, etag) = await GetAsync(admin, $"/api/v1/users/{userId}");
        return await SendAsync(admin, HttpMethod.Put, $"/api/v1/users/{userId}", ProfileBody(user, departmentId), etag);
    }

    public static object ProfileBody(JsonElement user, Guid? departmentId) => new
    {
        name = user.GetProperty("name").GetString(),
        email = user.GetProperty("email").GetString(),
        title = user.GetProperty("title").GetString(),
        departmentId,
    };

    public static async Task MoveToAsync(HttpClient admin, Guid userId, Guid departmentId) =>
        Assert.Equal(HttpStatusCode.OK, (await TransferAsync(admin, userId, departmentId)).StatusCode);

    /// <summary>A signed-in user holding exactly these system permissions (none: no role), placed in the department when one is given.</summary>
    public static async Task<TestUser> UserWithAsync(
        ApiFactory factory, HttpClient admin, Guid? departmentId, params string[] permissions)
    {
        Guid[] roles = [];
        if (permissions.Length > 0)
        {
            var (role, _) = await CreateRoleAsync(admin, Unique("depts"), RoleScope.System, permissions);
            roles = [role];
        }

        var user = await ReadyUserAsync(factory, admin, "depuser", roles);
        if (departmentId is { } id)
        {
            await MoveToAsync(admin, user.Id, id);
        }

        return user;
    }

    /// <summary>Makes the people members of the project with the built-in role given by <paramref name="roleKey"/>, next to the administrator.</summary>
    public static async Task AddMembersAsync(HttpClient admin, Guid projectId, string roleKey, params Guid[] users) =>
        await AddMembersWithRoleAsync(admin, projectId, await RoleIdAsync(admin, roleKey), users);

    /// <summary>The same with a role of the test's own.</summary>
    public static async Task AddMembersWithRoleAsync(HttpClient admin, Guid projectId, Guid role, params Guid[] users)
    {
        var (project, etag) = await GetProjectAsync(admin, projectId);
        var members = project.GetProperty("members").EnumerateArray()
            .Select(m => (m.GetProperty("userId").GetGuid(), m.GetProperty("roleId").GetGuid()))
            .Concat(users.Select(u => (u, role)))
            .ToArray();
        Assert.Equal(HttpStatusCode.OK, (await PutMembersAsync(admin, projectId, MembersBody(members), etag)).StatusCode);
    }

    public static async Task<List<JsonElement>> ItemsAsync(HttpClient client, string url) =>
        [.. (await GetPageAsync(client, url)).GetProperty("items").EnumerateArray()];

    public static async Task<JsonElement> GetPageAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(new Uri(url, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    public static async Task<HttpStatusCode> StatusAsync(HttpClient client, string url) =>
        (await client.GetAsync(new Uri(url, UriKind.Relative))).StatusCode;
}
