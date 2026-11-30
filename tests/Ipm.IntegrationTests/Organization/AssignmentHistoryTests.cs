using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ipm.Domain.Config;
using Ipm.Domain.Organization;
using Ipm.Domain.Work;
using Ipm.Infrastructure.Persistence;
using Ipm.Infrastructure.Persistence.Seeding;
using Ipm.IntegrationTests.Config;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Ipm.IntegrationTests.Approvals.ApprovalApi;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;
using static Ipm.IntegrationTests.Work.WorkApi;

namespace Ipm.IntegrationTests.Organization;

/// <summary>
/// Scenario 3 of docs/modules/12-departments.md (R6, R10, R15): every path that changes the assignees writes the assignment history with the
/// assignee's department, in the same save, and it is audited.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AssignmentHistoryTests(ApiFactory factory)
{
    private async Task<T> QueryAsync<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private Task<List<WorkItemAssignment>> RowsAsync(Guid itemId) => QueryAsync(db => db.WorkItemAssignments.AsNoTracking()
        .Where(a => a.WorkItemId == itemId).OrderBy(a => a.AssignedAt).ThenBy(a => a.Id).ToListAsync());

    private static async Task<List<JsonElement>> AuditAsync(HttpClient client, string query) =>
        [.. (await GetAsync(client, $"/api/v1/audit?pageSize=200&{query}")).Body.GetProperty("items").EnumerateArray()];

    private static string[] Actions(IEnumerable<JsonElement> events) => [.. events.Select(e => e.GetProperty("action").GetString()!)];

    [Fact]
    public async Task R6_creating_with_assignees_opens_a_row_for_each_with_their_department()
    {
        using var admin = await factory.AdminClientAsync();
        var adminId = await MyIdAsync(admin);
        var (project, _) = await NewProjectAsync(admin);
        var reem = await UserIdAsync(admin, "reem");
        var fahad = await UserIdAsync(admin, "fahad");

        var (id, _, _) = await CreateAsync(admin, project, assignees: [reem, fahad]);
        var (empty, _, _) = await CreateAsync(admin, project);

        var rows = await RowsAsync(id);
        Assert.Equal(2, rows.Count);
        Assert.Equal(IdentitySeeder.DepartmentIds.BusinessAnalysis, rows.Single(r => r.UserId == reem).DepartmentId);
        Assert.Equal(IdentitySeeder.DepartmentIds.InformationTechnology, rows.Single(r => r.UserId == fahad).DepartmentId);
        Assert.All(rows, r =>
        {
            Assert.Equal(project, r.ProjectId);
            Assert.Equal(adminId, r.AssignedBy);
            Assert.Equal(adminId, r.CreatedBy);
            Assert.NotEqual(default, r.AssignedAt);
            Assert.Null(r.UnassignedAt);
            Assert.Null(r.UnassignedBy);
        });
        Assert.Empty(await RowsAsync(empty));
    }

    [Fact]
    public async Task R6_R15_an_update_closes_the_removed_rows_keeps_the_others_and_is_audited()
    {
        using var admin = await factory.AdminClientAsync();
        var adminId = await MyIdAsync(admin);
        var (project, _) = await NewProjectAsync(admin);
        var reem = await UserIdAsync(admin, "reem");
        var fahad = await UserIdAsync(admin, "fahad");
        var (id, etag, item) = await CreateAsync(admin, project, assignees: [reem, fahad]);
        var kept = (await RowsAsync(id)).Single(r => r.UserId == reem);

        var removed = await PutItemAsync(admin, id, UpdateBody(item, assignees: [reem]), etag);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);

        var rows = await RowsAsync(id);
        Assert.Equal(2, rows.Count);
        var closed = rows.Single(r => r.UserId == fahad);
        Assert.NotNull(closed.UnassignedAt);
        Assert.Equal(adminId, closed.UnassignedBy);
        var untouched = rows.Single(r => r.UserId == reem);
        Assert.Equal(kept.Id, untouched.Id);
        Assert.Equal(kept.Version, untouched.Version);
        Assert.Null(untouched.UnassignedAt);

        // A change of something else writes nothing.
        var renamed = await PutItemAsync(admin, id, UpdateBody(await ReadAsync(removed), title: "عنوان آخر"), removed.Headers.ETag);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(2, (await RowsAsync(id)).Count);

        // Assigning again opens a new period and leaves the closed one.
        var back = await PutItemAsync(admin, id, UpdateBody(await ReadAsync(renamed), assignees: [reem, fahad]), renamed.Headers.ETag);
        Assert.Equal(HttpStatusCode.OK, back.StatusCode);
        var periods = (await RowsAsync(id)).Where(r => r.UserId == fahad).ToList();
        Assert.Equal(2, periods.Count);
        Assert.Equal(closed.UnassignedAt, periods.Single(r => r.Id == closed.Id).UnassignedAt);
        Assert.Null(periods.Single(r => r.Id != closed.Id).UnassignedAt);

        // The project is new and has only this item.
        var events = await AuditAsync(admin, $"projectId={project}&subjectType=workItem");
        var actions = Actions(events);
        Assert.Equal(3, actions.Count(a => a == "workItem.assignment_added"));
        Assert.Equal(1, actions.Count(a => a == "workItem.assignment_removed"));
        var removal = events.Single(e => e.GetProperty("action").GetString() == "workItem.assignment_removed");
        Assert.Equal("workItem", removal.GetProperty("subjectType").GetString());
        Assert.Equal(project, removal.GetProperty("projectId").GetGuid());
        Assert.Equal(item.GetProperty("ref").GetString(), removal.GetProperty("subjectLabel").GetString());
        Assert.Contains(removal.GetProperty("changes").EnumerateArray(), c => c.GetProperty("field").GetString() == "unassignedAt");

        // The filter by action finds the removals only.
        var filtered = await AuditAsync(admin, $"projectId={project}&action=workItem.assignment_removed");
        Assert.Equal(["workItem.assignment_removed"], Actions(filtered));
    }

    [Fact]
    public async Task R6_the_bulk_assign_action_writes_the_rows_of_every_item()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var reem = await UserIdAsync(admin, "reem");
        var fahad = await UserIdAsync(admin, "fahad");
        var (first, _, _) = await CreateAsync(admin, project, assignees: [reem]);
        var (second, _, _) = await CreateAsync(admin, project);

        var results = await BulkAsync(admin, [first, second], new { kind = "assign", assigneeIds = new[] { fahad } });
        Assert.All(results.EnumerateArray(), r => Assert.True(r.GetProperty("ok").GetBoolean()));

        var rows = await RowsAsync(first);
        Assert.NotNull(rows.Single(r => r.UserId == reem).UnassignedAt);
        Assert.Null(rows.Single(r => r.UserId == fahad).UnassignedAt);
        var only = Assert.Single(await RowsAsync(second));
        Assert.Equal(fahad, only.UserId);
        Assert.Equal(IdentitySeeder.DepartmentIds.InformationTechnology, only.DepartmentId);
        Assert.Null(only.UnassignedAt);
    }

    [Fact]
    public async Task R6_an_approved_sensitive_change_of_the_assignees_writes_the_rows()
    {
        using var admin = await factory.AdminClientAsync();
        var adminId = await MyIdAsync(admin);
        var (project, _) = await NewProjectAsync(admin);
        var reem = await UserIdAsync(admin, "reem");
        var fahad = await UserIdAsync(admin, "fahad");
        var (id, _, _) = await CreateAsync(admin, project, assignees: [reem]);

        // The requester may assign but holds no audit.override (which would apply the change at submission): a second project manager.
        var requester = await ReadyUserAsync(factory, admin, "pm");
        var manager = await RoleIdAsync(admin, "project_manager");
        var member = await RoleIdAsync(admin, "team_member");
        var (_, projectEtag) = await GetProjectAsync(admin, project);
        var members = await PutMembersAsync(
            admin, project, MembersBody((adminId, manager), (requester.Id, manager), (reem, member), (fahad, member)), projectEtag);
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        var template = await CreateTemplateAsync(
            admin, "sensitive-change", [Stage(1, "الاعتماد", "user", adminId.ToString())], ["assigneeIds"],
            new { projectIds = new[] { project }, actions = new[] { "change" }, priority = 30 });

        var submitted = await SubmitChangeAsync(requester.Client, template, "work-item", id, new { assigneeIds = fahad.ToString() });
        Assert.Equal(HttpStatusCode.Created, submitted.StatusCode);
        Assert.Single(await RowsAsync(id)); // nothing changes before the decision

        await ApproveAllAsync(admin, (await ReadAsync(submitted)).GetProperty("id").GetGuid());

        var rows = await RowsAsync(id);
        Assert.Equal(2, rows.Count);
        var removed = rows.Single(r => r.UserId == reem);
        Assert.NotNull(removed.UnassignedAt);
        Assert.Equal(adminId, removed.UnassignedBy);
        var added = rows.Single(r => r.UserId == fahad);
        Assert.Null(added.UnassignedAt);
        Assert.Equal(adminId, added.AssignedBy);
        Assert.Equal(IdentitySeeder.DepartmentIds.InformationTechnology, added.DepartmentId);
    }

    [Fact]
    public async Task R5_R6_a_row_keeps_the_department_of_the_time_of_the_assignment_and_a_transfer_is_audited()
    {
        using var admin = await factory.AdminClientAsync();
        var (userId, _) = await CreateUserAsync(admin, Unique("hist"));
        var (project, projectEtag) = await CreateProjectAsync(admin);
        var members = await PutMembersAsync(
            admin, project,
            MembersBody((await MyIdAsync(admin), await RoleIdAsync(admin, "project_manager")), (userId, await RoleIdAsync(admin, "team_member"))),
            projectEtag);
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        var typed = await SendAsync(
            admin, HttpMethod.Put, $"/api/v1/projects/{project}/work-item-types",
            new { allowedTypeIds = new[] { await TypeIdAsync(admin, "task") }, defaultTypeId = await TypeIdAsync(admin, "task") }, members.Headers.ETag);
        Assert.Equal(HttpStatusCode.OK, typed.StatusCode);
        var (before, _, _) = await CreateAsync(admin, project, assignees: [userId]);

        // Saved directly, so the history is shown to depend on the interceptor alone (the transfer endpoint has its own tests).
        var department = Department.Create(Unique("dept"), null);
        await QueryAsync(async db =>
        {
            db.Departments.Add(department);
            await db.SaveChangesAsync();
            var user = await db.Users.SingleAsync(u => u.Id == userId);
            Assert.Equal(Department.DefaultId, user.DepartmentId);
            Assert.True(user.MoveToDepartment(department.Id));
            return await db.SaveChangesAsync();
        });

        var (current, etag) = await GetItemAsync(admin, before);
        Assert.Equal(HttpStatusCode.OK, (await PutItemAsync(admin, before, UpdateBody(current, title: "بعد النقل"), etag)).StatusCode);
        var (after, _, _) = await CreateAsync(admin, project, assignees: [userId]);

        Assert.Equal(Department.DefaultId, Assert.Single(await RowsAsync(before)).DepartmentId);
        Assert.Equal(department.Id, Assert.Single(await RowsAsync(after)).DepartmentId);

        var transfer = Assert.Single(await AuditAsync(admin, $"subjectId={userId}&action=user.transferred"));
        Assert.Equal("user", transfer.GetProperty("subjectType").GetString());

        await QueryAsync(async db =>
        {
            var stored = await db.Departments.SingleAsync(d => d.Id == department.Id);
            stored.Update(Unique("renamed"), "وصف");
            await db.SaveChangesAsync();
            Assert.True(stored.Deactivate(0).IsSuccess);
            return await db.SaveChangesAsync();
        });

        var departmentEvents = Actions(await AuditAsync(admin, $"subjectId={department.Id}&subjectType=department"));
        Assert.Equal(["department.activation", "department.updated", "department.created"], departmentEvents);
    }

    [Fact]
    public async Task R10_reaching_a_done_status_stamps_the_completion_time_and_reopening_clears_it()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var fahad = await UserIdAsync(admin, "fahad");
        var (id, _, _) = await CreateAsync(admin, project, assignees: [fahad]);
        Task<DateTimeOffset?> CompletedAtAsync() => QueryAsync(db => db.WorkItems.Where(i => i.Id == id).Select(i => i.CompletedAt).SingleAsync());

        await MoveAsync(admin, id, "in_progress", "in_review");
        Assert.Null(await CompletedAtAsync());

        await MoveAsync(admin, id, "completed");
        Assert.NotNull(await CompletedAtAsync());

        var (_, etag) = await GetItemAsync(admin, id);
        var reopened = await SendAsync(admin, HttpMethod.Post, $"/api/v1/work-items/{id}/reopen", new { comment = "سبب" }, etag);
        Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
        Assert.Null(await CompletedAtAsync());
    }

    [Fact]
    public async Task R6_a_second_save_after_a_failed_one_records_only_the_assignees_it_really_saves()
    {
        using var admin = await factory.AdminClientAsync();
        var adminId = await MyIdAsync(admin);
        var (project, _) = await NewProjectAsync(admin);
        var reem = await UserIdAsync(admin, "reem");
        var fahad = await UserIdAsync(admin, "fahad");
        var abdullah = await UserIdAsync(admin, "abdullah");
        var (id, _, _) = await CreateAsync(admin, project, assignees: [reem, fahad]);
        var kept = (await RowsAsync(id)).Single(r => r.UserId == reem);

        await QueryAsync(async db =>
        {
            var item = await db.WorkItems.SingleAsync(i => i.Id == id);
            item.SetAssignees([fahad, abdullah]);
            var duplicate = Department.Create(Department.DefaultName, null); // the unique name makes the whole save fail
            db.Departments.Add(duplicate);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            db.Entry(duplicate).State = EntityState.Detached;

            // reem stays after all, abdullah is not added, fahad leaves.
            item.SetAssignees([reem, adminId]);
            return await db.SaveChangesAsync();
        });

        var rows = await RowsAsync(id);
        Assert.Equal(3, rows.Count);
        Assert.DoesNotContain(rows, r => r.UserId == abdullah);
        var untouched = rows.Single(r => r.UserId == reem);
        Assert.Equal(kept.Id, untouched.Id);
        Assert.Equal(kept.Version, untouched.Version);
        Assert.Null(untouched.UnassignedAt);
        Assert.NotNull(rows.Single(r => r.UserId == fahad).UnassignedAt);
        Assert.Null(rows.Single(r => r.UserId == adminId).UnassignedAt);
    }

    [Fact]
    public async Task R10_an_item_whose_workflow_starts_in_a_done_status_is_completed_from_its_creation()
    {
        using var admin = await factory.AdminClientAsync();
        var (done, _) = await WorkflowApi.CreateStatusAsync(admin, ConfigApi.NewKey("dn"), category: "done");
        var (open, _) = await WorkflowApi.CreateStatusAsync(admin, ConfigApi.NewKey("op"));
        var workflow = await admin.PostAsJsonAsync(
            new Uri("/api/v1/workflows", UriKind.Relative),
            WorkflowApi.WorkflowBody(ConfigApi.NewKey("dw"), [done, open], done, [WorkflowApi.Move(done, open)]));
        Assert.Equal(HttpStatusCode.Created, workflow.StatusCode);
        var workflowId = (await ReadAsync(workflow)).GetProperty("id").GetGuid();
        var (type, typeEtag) = await ConfigApi.CreateTypeAsync(admin, ConfigApi.NewKey("dt"));
        var bound = await SendAsync(
            admin, HttpMethod.Put, $"/api/v1/work-item-types/{type}", new { name = "نوع", color = "#112233", icon = "task", workflowId }, typeEtag);
        Assert.Equal(HttpStatusCode.OK, bound.StatusCode);
        var (project, _) = await NewProjectAsync(admin);
        var (_, projectEtag) = await GetProjectAsync(admin, project);
        var allowed = await SendAsync(
            admin, HttpMethod.Put, $"/api/v1/projects/{project}/work-item-types", new { allowedTypeIds = new[] { type }, defaultTypeId = type }, projectEtag);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        var created = await admin.PostAsJsonAsync(
            new Uri("/api/v1/work-items", UriKind.Relative), new { projectId = project, typeId = type, title = "منجز", assigneeIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ReadAsync(created)).GetProperty("id").GetGuid();

        var stored = await QueryAsync(db => db.WorkItems.AsNoTracking().SingleAsync(i => i.Id == id));
        Assert.Equal(done, stored.StatusId);
        Assert.NotNull(stored.CompletedAt);
        Assert.Equal(0, await QueryAsync(db => db.WorkItemStatusChanges.CountAsync(c => c.WorkItemId == id)));
    }

    /// <summary>Holds whatever the other tests did to the shared database: seeded items included.</summary>
    [Fact]
    public async Task R1_R6_the_seed_and_every_item_agree_with_their_history()
    {
        var (items, open, departments, defaultDepartment) = await QueryAsync(async db => (
            await db.WorkItems.AsNoTracking().Select(i => new { i.Id, i.Ref, i.AssigneeIds, i.CompletedAt, i.StatusId }).ToListAsync(),
            await db.WorkItemAssignments.AsNoTracking().Where(a => a.UnassignedAt == null).ToListAsync(),
            await db.Departments.AsNoTracking().ToListAsync(),
            await db.Departments.AsNoTracking().SingleAsync(d => d.IsDefault)));

        var byItem = open.ToLookup(a => a.WorkItemId, a => a.UserId);
        Assert.All(items, i => Assert.Equal(i.AssigneeIds.Order(), byItem[i.Id].Order()));

        Assert.Equal(Department.DefaultId, defaultDepartment.Id);
        Assert.Equal(Department.DefaultName, defaultDepartment.Name);
        Assert.Subset(
            departments.Select(d => d.Id).ToHashSet(),
            new HashSet<Guid>
            {
                IdentitySeeder.DepartmentIds.InformationTechnology, IdentitySeeder.DepartmentIds.ProjectManagement,
                IdentitySeeder.DepartmentIds.Quality, IdentitySeeder.DepartmentIds.BusinessAnalysis,
            });

        // The seeded users (fixed ids) have one open membership in their current department.
        var seeded = await QueryAsync(async db => await (
                from u in db.Users.AsNoTracking()
                where u.UserName == "admin" || u.UserName == "khaled" || u.UserName == "noura" || u.UserName == "fahad"
                    || u.UserName == "reem" || u.UserName == "abdullah" || u.UserName == "mona"
                select new { u.DepartmentId, Open = db.DepartmentMemberships.Where(m => m.UserId == u.Id && m.ToAt == null).Select(m => m.DepartmentId).ToList() })
            .ToListAsync());
        Assert.Equal(7, seeded.Count);
        Assert.All(seeded, u => Assert.Equal([u.DepartmentId], u.Open));

        // R10 on the seeded items (fixed ids): a completion time exactly for the ones in a done status.
        var done = (await QueryAsync(db => db.Statuses.Where(s => s.Category == StatusCategory.Done).Select(s => s.Id).ToListAsync())).ToHashSet();
        var seededItems = items.Where(i => i.Id.ToString().StartsWith("01970000-0000-7000-8009-", StringComparison.Ordinal)).ToList();
        Assert.Contains(seededItems, i => i.CompletedAt is not null);
        Assert.All(seededItems, i => Assert.Equal(done.Contains(i.StatusId), i.CompletedAt is not null));
    }
}
