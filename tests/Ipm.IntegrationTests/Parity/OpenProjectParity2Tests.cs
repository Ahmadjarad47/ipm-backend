using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ipm.Domain.Work;
using Ipm.Infrastructure.Persistence;
using Ipm.IntegrationTests.Config;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;
using static Ipm.IntegrationTests.Work.WorkApi;

namespace Ipm.IntegrationTests.Parity;

/// <summary>Scenarios 1 to 8 of docs/modules/15-openproject-parity-2.md.</summary>
[Collection(ApiCollection.Name)]
public sealed class OpenProjectParity2Tests(ApiFactory factory)
{
    private static string Today => DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string Tomorrow => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<string?> CodeOfAsync(HttpResponseMessage response) => (await ProblemAsync(response)).Code;

    private static Task<HttpResponseMessage> LogAsync(HttpClient client, Guid item, decimal hours, string? day = null, Guid? userId = null) =>
        client.PostAsJsonAsync(new Uri($"/api/v1/work-items/{item}/time-entries", UriKind.Relative), new { spentOn = day ?? Today, hours, userId, comment = "عمل" });

    private static EntityTagHeaderValue ETagOf(JsonElement body) => new($"\"{body.GetProperty("version").GetUInt32()}\"");

    [Fact]
    public async Task Scenario_1_R1_R4_time_is_logged_checked_summed_and_guarded()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        using var fahad = await factory.SignedInClientAsync("fahad", ApiFactory.DemoPassword);
        using var abdullah = await factory.SignedInClientAsync("abdullah", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var (parent, _, _) = await CreateAsync(admin, project, "feature");
        var (item, _, _) = await CreateAsync(admin, project, "task", parentId: parent);

        var logged = await LogAsync(reem, item, 1.5m);
        Assert.Equal(HttpStatusCode.Created, logged.StatusCode);
        var entry = await ReadAsync(logged);
        Assert.Equal(1.5m, (await GetItemAsync(reem, item)).Body.GetProperty("spentHours").GetDecimal());
        Assert.Equal(1.5m, (await GetItemAsync(reem, parent)).Body.GetProperty("totals").GetProperty("spentHours").GetDecimal());

        Assert.Equal("TimeEntry.Invalid", await CodeOfAsync(await LogAsync(reem, item, 0)));
        Assert.Equal("TimeEntry.Invalid", await CodeOfAsync(await LogAsync(reem, item, 1000)));
        Assert.Equal("TimeEntry.Invalid", await CodeOfAsync(await LogAsync(reem, item, 1, Tomorrow)));
        Assert.Equal(HttpStatusCode.Forbidden, (await LogAsync(reem, item, 1, userId: await UserIdAsync(admin, "fahad"))).StatusCode);

        // R2: fahad (team member) sees only his own entries; abdullah (viewer, time.view) sees everyone's.
        Assert.Empty((await GetAsync(fahad, $"/api/v1/work-items/{item}/time-entries")).Body.EnumerateArray());
        Assert.Single((await GetAsync(abdullah, $"/api/v1/work-items/{item}/time-entries")).Body.EnumerateArray());
        var page = (await GetAsync(abdullah, $"/api/v1/time-entries?projectId={project}")).Body;
        Assert.Equal(1.5m, page.GetProperty("totalHours").GetDecimal());

        // R3: the owner edits their entry; someone without time.manage cannot.
        var id = entry.GetProperty("id").GetGuid();
        var body = new { spentOn = Today, hours = 2m, comment = "تعديل" };
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(fahad, HttpMethod.Put, $"/api/v1/time-entries/{id}", body, ETagOf(entry))).StatusCode);
        var edited = await SendAsync(reem, HttpMethod.Put, $"/api/v1/time-entries/{id}", body, ETagOf(entry));
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await SendAsync(reem, HttpMethod.Put, $"/api/v1/time-entries/{id}", body, ETagOf(entry))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(admin, HttpMethod.Delete, $"/api/v1/time-entries/{id}", null, edited.Headers.ETag)).StatusCode);
        Assert.Equal(0m, (await GetItemAsync(reem, item)).Body.GetProperty("spentHours").GetDecimal());
    }

    [Fact]
    public async Task Scenario_2_R5_activity_names_are_unique_and_there_is_one_default()
    {
        using var admin = await factory.AdminClientAsync();
        var name = $"نشاط {Guid.NewGuid():N}"[..12];
        var first = await admin.PostAsJsonAsync(new Uri("/api/v1/time-activities", UriKind.Relative), new { name, isDefault = true });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(new Uri("/api/v1/time-activities", UriKind.Relative), new { name })).StatusCode);

        var second = await admin.PostAsJsonAsync(new Uri("/api/v1/time-activities", UriKind.Relative), new { name = name + "2", isDefault = true });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var defaults = (await GetAsync(admin, "/api/v1/time-activities")).Body.EnumerateArray().Where(a => a.GetProperty("isDefault").GetBoolean()).ToList();
        Assert.Equal(name + "2", defaults.Single().GetProperty("name").GetString());
    }

    [Fact]
    public async Task Scenario_3_R6_imported_history_comes_newest_first_with_the_actor_name()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var (item, _, _) = await CreateAsync(admin, project);
        var me = await MyIdAsync(admin);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.WorkItemHistory.Add(WorkItemHistoryEntry.Create(Guid.NewGuid(), item, 1, DateTimeOffset.UtcNow.AddDays(-2), me, [new HistoryChange("status", null, "جديد")]));
            db.WorkItemHistory.Add(WorkItemHistoryEntry.Create(Guid.NewGuid(), item, 2, DateTimeOffset.UtcNow.AddDays(-1), me, [new HistoryChange("status", "جديد", "قيد التنفيذ")]));
            await db.SaveChangesAsync();
        }

        var history = (await GetAsync(admin, $"/api/v1/work-items/{item}/openproject-history")).Body.EnumerateArray().ToList();
        Assert.Equal([2, 1], history.Select(h => h.GetProperty("version").GetInt32()));
        Assert.Equal("قيد التنفيذ", history[0].GetProperty("changes")[0].GetProperty("to").GetString());
        Assert.False(string.IsNullOrEmpty(history[0].GetProperty("actorName").GetString()));
    }

    [Fact]
    public async Task Scenario_4_R7_R8_reactions_count_once_per_person_and_emoji()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var (item, _, _) = await CreateAsync(admin, project);
        var comment = await ReadAsync(await admin.PostAsJsonAsync(new Uri("/api/v1/comments", UriKind.Relative), new { subjectType = "work-item", subjectId = item, body = "مرحبا" }));
        var id = comment.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await reem.PutAsync(new Uri($"/api/v1/comments/{id}/reactions/thumbs_up", UriKind.Relative), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await reem.PutAsync(new Uri($"/api/v1/comments/{id}/reactions/thumbs_up", UriKind.Relative), null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await reem.PutAsync(new Uri($"/api/v1/comments/{id}/reactions/skull", UriKind.Relative), null)).StatusCode);

        var listed = (await GetAsync(reem, $"/api/v1/comments?subjectType=work-item&subjectId={item}")).Body.GetProperty("items")[0].GetProperty("reactions");
        Assert.Equal(1, listed[0].GetProperty("count").GetInt32());
        Assert.True(listed[0].GetProperty("mine").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await reem.DeleteAsync(new Uri($"/api/v1/comments/{id}/reactions/thumbs_up", UriKind.Relative))).StatusCode);
        Assert.Empty((await GetAsync(reem, $"/api/v1/comments?subjectType=work-item&subjectId={item}")).Body.GetProperty("items")[0].GetProperty("reactions").EnumerateArray());
    }

    [Fact]
    public async Task Scenario_5_R9_R10_a_linked_department_brings_and_takes_its_employees()
    {
        using var admin = await factory.AdminClientAsync();
        var department = await ReadAsync(await admin.PostAsJsonAsync(new Uri("/api/v1/departments", UriKind.Relative), new { name = $"قسم {Guid.NewGuid():N}"[..12] }));
        var departmentId = department.GetProperty("id").GetGuid();
        var employee = await NewUserAsync(admin, departmentId);
        var outsider = await NewUserAsync(admin, null);
        var (project, _) = await NewProjectAsync(admin);
        var member = await RoleIdAsync(admin, "team_member");

        var (_, etag) = await GetProjectAsync(admin, project);
        var linked = await SendAsync(admin, HttpMethod.Put, $"/api/v1/projects/{project}/departments", new { departments = new[] { new { departmentId, roleId = member } } }, etag);
        Assert.Equal(HttpStatusCode.OK, linked.StatusCode);
        var members = (await ReadAsync(linked)).GetProperty("members").EnumerateArray().ToList();
        var viaDepartment = members.Single(m => m.GetProperty("userId").GetGuid() == employee);
        Assert.Equal(departmentId, viaDepartment.GetProperty("viaDepartmentId").GetGuid());

        // R10: someone who moves into the department joins the project.
        var (user, userEtag) = await GetAsync(admin, $"/api/v1/users/{outsider}");
        var moved = await SendAsync(admin, HttpMethod.Put, $"/api/v1/users/{outsider}",
            new { name = user.GetProperty("name").GetString(), email = user.GetProperty("email").GetString(), departmentId }, userEtag);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Contains((await GetProjectAsync(admin, project)).Body.GetProperty("members").EnumerateArray(), m => m.GetProperty("userId").GetGuid() == outsider);

        // Unlinking takes away only those who came through the department.
        var (_, current) = await GetProjectAsync(admin, project);
        var unlinked = await SendAsync(admin, HttpMethod.Put, $"/api/v1/projects/{project}/departments", new { departments = Array.Empty<object>() }, current);
        var left = (await ReadAsync(unlinked)).GetProperty("members").EnumerateArray().Select(m => m.GetProperty("userId").GetGuid()).ToList();
        Assert.DoesNotContain(employee, left);
        Assert.DoesNotContain(outsider, left);
        Assert.Contains(await UserIdAsync(admin, "reem"), left);
    }

    [Fact]
    public async Task Scenario_6_R11_extra_roles_add_their_permissions_and_must_be_project_roles()
    {
        using var admin = await factory.AdminClientAsync();
        using var abdullah = await factory.SignedInClientAsync("abdullah", ApiFactory.DemoPassword); // a viewer in NewProjectAsync
        var (project, _) = await NewProjectAsync(admin);
        var (item, itemEtag, itemBody) = await CreateAsync(admin, project);
        Assert.Equal(HttpStatusCode.Forbidden, (await PutItemAsync(abdullah, item, UpdateBody(itemBody, title: "قارئ"), itemEtag)).StatusCode);

        var (projectBody, etag) = await GetProjectAsync(admin, project);
        var abdullahId = await UserIdAsync(admin, "abdullah");
        var teamMember = await RoleIdAsync(admin, "team_member");
        object Members(Guid extra) => new
        {
            members = projectBody.GetProperty("members").EnumerateArray().Select(m => new
            {
                userId = m.GetProperty("userId").GetGuid(),
                roleId = m.GetProperty("roleId").GetGuid(),
                extraRoleIds = m.GetProperty("userId").GetGuid() == abdullahId ? new[] { extra } : Array.Empty<Guid>(),
            }).ToArray(),
        };

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SendAsync(admin, HttpMethod.Put, $"/api/v1/projects/{project}/members", Members(await RoleIdAsync(admin, "staff")), etag)).StatusCode);
        var set = await SendAsync(admin, HttpMethod.Put, $"/api/v1/projects/{project}/members", Members(teamMember), etag);
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var (fresh, freshEtag) = await GetItemAsync(abdullah, item);
        Assert.Equal(HttpStatusCode.OK, (await PutItemAsync(abdullah, item, UpdateBody(fresh, title: "صار يعدّل"), freshEtag)).StatusCode);
    }

    [Fact]
    public async Task Scenario_7_R12_R13_transition_rules_follow_the_roles_and_the_author()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        using var fahad = await factory.SignedInClientAsync("fahad", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var pending = await StatusIdAsync(admin, "pending");
        var doing = await StatusIdAsync(admin, "in_progress");
        var manager = await RoleIdAsync(admin, "project_manager");
        var teamMember = await RoleIdAsync(admin, "team_member");

        var workflow = await admin.PostAsJsonAsync(new Uri("/api/v1/workflows", UriKind.Relative), new
        {
            key = $"wf_{Guid.NewGuid():N}"[..20],
            name = "سير بقواعد",
            scope = "work-item",
            statusIds = new[] { pending, doing },
            initialStatusId = pending,
            transitions = new[]
            {
                new
                {
                    fromStatusId = pending, toStatusId = doing, permission = (string?)null, requiresAssignee = false, requiresApproval = false,
                    blockedByOpenDependencies = false,
                    rules = new object[] { new { roleId = manager, when = "always" }, new { roleId = teamMember, when = "author" } },
                },
            },
        });
        Assert.Equal(HttpStatusCode.Created, workflow.StatusCode);
        var workflowId = (await ReadAsync(workflow)).GetProperty("id").GetGuid();
        var task = await TypeIdAsync(admin, "task");
        var (_, etag) = await GetProjectAsync(admin, project);
        var overrides = new Dictionary<Guid, Guid> { [task] = workflowId };
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, HttpMethod.Put, $"/api/v1/projects/{project}/workflow-overrides", new { overrides }, etag)).StatusCode);

        var (reemItem, _, _) = await CreateAsync(reem, project);
        var (fahadView, fahadEtag) = await GetItemAsync(fahad, reemItem);
        Assert.Empty(fahadView.GetProperty("allowedToStatusIds").EnumerateArray());
        Assert.Equal("WorkItem.TransitionNotAllowed", await CodeOfAsync(await TransitionItemAsync(fahad, reemItem, doing, fahadEtag)));

        var (reemView, reemEtag) = await GetItemAsync(reem, reemItem);
        Assert.Equal([doing], reemView.GetProperty("allowedToStatusIds").EnumerateArray().Select(s => s.GetGuid()));
        Assert.Equal(HttpStatusCode.OK, (await TransitionItemAsync(reem, reemItem, doing, reemEtag)).StatusCode);

        // The administrator is not bound by the rules.
        var (adminItem, adminEtag, _) = await CreateAsync(fahad, project);
        _ = adminEtag;
        var (_, freshEtag) = await GetItemAsync(admin, adminItem);
        Assert.Equal(HttpStatusCode.OK, (await TransitionItemAsync(admin, adminItem, doing, freshEtag)).StatusCode);

        var badRule = await admin.PostAsJsonAsync(new Uri("/api/v1/workflows", UriKind.Relative), new
        {
            key = $"wf_{Guid.NewGuid():N}"[..20], name = "قاعدة غلط", scope = "work-item", statusIds = new[] { pending, doing }, initialStatusId = pending,
            transitions = new[] { new { fromStatusId = pending, toStatusId = doing, permission = (string?)null, requiresAssignee = false, requiresApproval = false, blockedByOpenDependencies = false, rules = new object[] { new { roleId = await RoleIdAsync(admin, "staff"), when = "always" } } } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, badRule.StatusCode);
    }

    private async Task<Guid> NewUserAsync(HttpClient admin, Guid? departmentId)
    {
        var username = Unique("dep");
        var response = await admin.PostAsJsonAsync(new Uri("/api/v1/users", UriKind.Relative), new
        {
            username, name = $"موظف {username}", email = $"{username}@test.example", systemRoleIds = Array.Empty<Guid>(), password = "Passw0rd123", departmentId,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        _ = factory;
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }
}
