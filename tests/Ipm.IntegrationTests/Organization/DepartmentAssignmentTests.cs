using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ipm.Domain.Organization;
using Ipm.Infrastructure.Persistence;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Organization.DepartmentApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;
using static Ipm.IntegrationTests.Work.WorkApi;

namespace Ipm.IntegrationTests.Organization;

/// <summary>Scenario 4 of docs/modules/12-departments.md (R6, R7, R10): the chosen department of an assignee, and the assignment history.</summary>
[Collection(ApiCollection.Name)]
public sealed class DepartmentAssignmentTests(ApiFactory factory)
{
    private static readonly Uri WorkItems = new("/api/v1/work-items", UriKind.Relative);

    private static object Pick(Guid user, Guid department) => new { userId = user, departmentId = department };

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, Guid project, Guid[] assignees, params object[] departments) =>
        await client.PostAsJsonAsync(
            WorkItems,
            new { projectId = project, typeId = await TypeIdAsync(client, "task"), title = "تكليف", assigneeIds = assignees, assigneeDepartments = departments });

    private static object Update(JsonElement item, Guid[] assignees, params object[] departments) => new
    {
        title = item.GetProperty("title").GetString(),
        description = item.GetProperty("description").GetString(),
        priority = item.GetProperty("priority").GetString(),
        assigneeIds = assignees,
        fields = item.GetProperty("fields"),
        assigneeDepartments = departments,
    };

    private static async Task AssertProblemAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, (await ProblemAsync(response)).Code);
    }

    /// <summary>A fresh project with two members, each in a department of their own.</summary>
    private static async Task<(Guid Project, Guid First, Guid FirstDepartment, Guid Second, Guid SecondDepartment)> SetUpAsync(HttpClient admin)
    {
        var (firstDepartment, _, _) = await CreateDepartmentAsync(admin);
        var (secondDepartment, _, _) = await CreateDepartmentAsync(admin);
        var first = await NewMemberAsync(admin, firstDepartment);
        var second = await NewMemberAsync(admin, secondDepartment);
        var (project, _) = await NewProjectAsync(admin);
        await AddMembersAsync(admin, project, "team_member", first, second);
        return (project, first, firstDepartment, second, secondDepartment);
    }

    [Fact]
    public async Task R7_a_new_assignee_must_belong_to_the_chosen_department()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, first, firstDepartment, second, secondDepartment) = await SetUpAsync(admin);

        await AssertProblemAsync(await PostAsync(admin, project, [first], Pick(first, secondDepartment)), "WorkItem.AssigneeNotInDepartment");
        await AssertProblemAsync(await PostAsync(admin, project, [first], Pick(first, Guid.NewGuid())), "WorkItem.AssigneeNotInDepartment");
        await AssertProblemAsync(
            await PostAsync(admin, project, [first, second], Pick(first, firstDepartment), Pick(second, firstDepartment)),
            "WorkItem.AssigneeNotInDepartment");

        // One entry for one of two: the other is accepted with their current department.
        var created = await PostAsync(admin, project, [first, second], Pick(first, firstDepartment));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await ReadAsync(created);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("completedAt").ValueKind);

        var rows = await ItemsOfAsync(admin, body.GetProperty("id").GetGuid());
        Assert.Equal(firstDepartment, rows.Single(r => r.GetProperty("userId").GetGuid() == first).GetProperty("departmentId").GetGuid());
        Assert.Equal(secondDepartment, rows.Single(r => r.GetProperty("userId").GetGuid() == second).GetProperty("departmentId").GetGuid());

        // The same rule on update, for the added one.
        var (empty, etag, item) = await CreateAsync(admin, project);
        await AssertProblemAsync(
            await PutItemAsync(admin, empty, Update(item, [second], Pick(second, firstDepartment)), etag), "WorkItem.AssigneeNotInDepartment");
        Assert.Equal(HttpStatusCode.OK, (await PutItemAsync(admin, empty, Update(item, [second], Pick(second, secondDepartment)), etag)).StatusCode);
    }

    [Fact]
    public async Task R7_the_entries_must_name_assignees_once_each()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, first, firstDepartment, second, secondDepartment) = await SetUpAsync(admin);
        const string code = "WorkItem.AssigneeDepartmentsInvalid";

        await AssertProblemAsync(await PostAsync(admin, project, [], Pick(first, firstDepartment)), code);
        await AssertProblemAsync(await PostAsync(admin, project, [first], Pick(second, secondDepartment)), code);
        await AssertProblemAsync(await PostAsync(admin, project, [first], Pick(first, firstDepartment), Pick(first, firstDepartment)), code);
        await AssertProblemAsync(await PostAsync(admin, project, [first], [null!]), "Validation.Failed");

        // Also when the assignees stay as they are.
        var (id, etag, item) = await CreateAsync(admin, project, assignees: [first]);
        await AssertProblemAsync(await PutItemAsync(admin, id, Update(item, [first], Pick(second, secondDepartment)), etag), code);

        var bulk = await BulkAsync(
            admin, [id], new { kind = "assign", assigneeIds = new[] { first }, assigneeDepartments = new[] { Pick(second, secondDepartment) } });
        Assert.False(bulk[0].GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task R7_an_unchanged_assignee_stays_after_a_transfer_and_keeps_their_old_department_in_the_history()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, first, firstDepartment, second, secondDepartment) = await SetUpAsync(admin);
        var (id, etag, item) = await CreateAsync(admin, project, assignees: [first]);
        await MoveToAsync(admin, first, secondDepartment);

        // Not re-checked, whatever the entry says.
        var kept = await PutItemAsync(admin, id, Update(item, [first, second], Pick(first, firstDepartment), Pick(second, secondDepartment)), etag);
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        var rows = await ItemsOfAsync(admin, id);
        Assert.Equal(firstDepartment, rows.Single(r => r.GetProperty("userId").GetGuid() == first).GetProperty("departmentId").GetGuid());

        // A new assignment from the old department is refused now.
        await AssertProblemAsync(await PostAsync(admin, project, [first], Pick(first, firstDepartment)), "WorkItem.AssigneeNotInDepartment");
    }

    [Fact]
    public async Task R4_R7_an_inactive_department_takes_no_new_assignment()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, first, firstDepartment, _, _) = await SetUpAsync(admin);

        // The API never leaves an active user in an inactive department, so the state is forced to prove the check on its own.
        async Task SetActiveAsync(bool active)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Departments
                .Where(d => d.Id == firstDepartment)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.IsActive, active));
        }

        await SetActiveAsync(false);
        try
        {
            await AssertProblemAsync(await PostAsync(admin, project, [first], Pick(first, firstDepartment)), "WorkItem.AssigneeNotInDepartment");
        }
        finally
        {
            await SetActiveAsync(true);
        }

        Assert.Equal(HttpStatusCode.Created, (await PostAsync(admin, project, [first], Pick(first, firstDepartment))).StatusCode);
    }

    [Fact]
    public async Task R7_in_a_bulk_assign_a_wrong_department_fails_only_the_items_that_add_the_person()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, first, firstDepartment, _, secondDepartment) = await SetUpAsync(admin);
        var (has, _, _) = await CreateAsync(admin, project, assignees: [first]);
        var (hasNot, _, _) = await CreateAsync(admin, project);

        var results = await BulkAsync(
            admin, [has, hasNot], new { kind = "assign", assigneeIds = new[] { first }, assigneeDepartments = new[] { Pick(first, secondDepartment) } });

        var byId = results.EnumerateArray().ToDictionary(r => r.GetProperty("id").GetGuid());
        Assert.True(byId[has].GetProperty("ok").GetBoolean());
        Assert.False(byId[hasNot].GetProperty("ok").GetBoolean());
        Assert.Equal(Ipm.Domain.Work.WorkItemErrors.AssigneeNotInDepartment.Description, byId[hasNot].GetProperty("message").GetString());
        Assert.Empty(await ItemsOfAsync(admin, hasNot));

        var right = await BulkAsync(
            admin, [hasNot], new { kind = "assign", assigneeIds = new[] { first }, assigneeDepartments = new[] { Pick(first, firstDepartment) } });
        Assert.True(right[0].GetProperty("ok").GetBoolean());
        Assert.Single(await ItemsOfAsync(admin, hasNot));
    }

    [Fact]
    public async Task R6_R10_the_assignments_are_listed_newest_first_to_those_who_see_the_item_and_completion_shows_on_the_item()
    {
        using var admin = await factory.AdminClientAsync();
        var adminId = await MyIdAsync(admin);
        var (project, first, firstDepartment, second, _) = await SetUpAsync(admin);
        var (id, etag, item) = await CreateAsync(admin, project, assignees: [first]);
        Assert.Equal(HttpStatusCode.OK, (await PutItemAsync(admin, id, Update(item, [second]), etag)).StatusCode);

        var rows = await ItemsOfAsync(admin, id);
        Assert.Equal(2, rows.Count);
        Assert.Equal(second, rows[0].GetProperty("userId").GetGuid());
        Assert.Equal(JsonValueKind.Null, rows[0].GetProperty("unassignedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, rows[0].GetProperty("unassignedBy").ValueKind);
        Assert.Equal(first, rows[1].GetProperty("userId").GetGuid());
        Assert.Equal(firstDepartment, rows[1].GetProperty("departmentId").GetGuid());
        Assert.Equal(adminId, rows[1].GetProperty("assignedBy").GetGuid());
        Assert.Equal(adminId, rows[1].GetProperty("unassignedBy").GetGuid());
        Assert.NotEqual(JsonValueKind.Null, rows[1].GetProperty("unassignedAt").ValueKind);
        Assert.NotEqual(Guid.Empty, rows[1].GetProperty("id").GetGuid());

        var outsider = await UserWithAsync(factory, admin, Department.DefaultId);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(outsider.Client, $"/api/v1/work-items/{id}/assignments"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(admin, $"/api/v1/work-items/{Guid.NewGuid()}/assignments"));
        await AddMembersAsync(admin, project, "viewer", outsider.Id);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(outsider.Client, $"/api/v1/work-items/{id}/assignments"));

        await MoveAsync(admin, id, "in_progress", "in_review", "completed");
        var (done, _) = await GetItemAsync(admin, id);
        Assert.NotEqual(default, done.GetProperty("completedAt").GetDateTimeOffset());
    }

    private static async Task<List<JsonElement>> ItemsOfAsync(HttpClient client, Guid itemId) =>
        [.. (await GetPageAsync(client, $"/api/v1/work-items/{itemId}/assignments")).EnumerateArray()];
}
