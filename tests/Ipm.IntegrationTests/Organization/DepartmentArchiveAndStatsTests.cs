using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ipm.Application.Common;
using Ipm.Domain.Identity;
using Ipm.IntegrationTests.Infrastructure;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Organization.DepartmentApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;
using static Ipm.IntegrationTests.Work.WorkApi;

namespace Ipm.IntegrationTests.Organization;

/// <summary>Scenarios 5, 6 and 7 of docs/modules/12-departments.md (R8, R9, R11, R12, R13, R14): the archive and the dashboard.</summary>
[Collection(ApiCollection.Name)]
public sealed class DepartmentArchiveAndStatsTests(ApiFactory factory)
{
    private const string PastDue = "2020-01-01";

    /// <summary>
    /// A department with two people, and their work in two projects: in <c>Open</c> not started (first), active (both), done (second),
    /// cancelled (first), overdue (first) and archived (first); in <c>Hidden</c> one not started (first).
    /// </summary>
    private sealed record Scene(
        Guid Department, Guid First, Guid Second, Guid Open, Guid Hidden,
        Guid Waiting, Guid Shared, Guid Done, Guid Cancelled, Guid Late, Guid Archived, Guid Elsewhere);

    private static async Task<Scene> SetUpAsync(HttpClient admin)
    {
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var first = await NewMemberAsync(admin, department, "first");
        var second = await NewMemberAsync(admin, department, "second");
        var (open, _) = await NewProjectAsync(admin);
        var (hidden, _) = await NewProjectAsync(admin);
        await AddMembersAsync(admin, open, "team_member", first, second);
        await AddMembersAsync(admin, hidden, "team_member", first);

        var (waiting, _, _) = await CreateAsync(admin, open, title: "بانتظار", assignees: [first]);
        var (shared, _, _) = await CreateAsync(admin, open, title: "مشترك", assignees: [first, second]);
        var (done, _, _) = await CreateAsync(admin, open, title: "منجز", assignees: [second], dueDate: PastDue);
        var (cancelled, _, _) = await CreateAsync(admin, open, title: "ملغى", assignees: [first], dueDate: PastDue);
        var (late, _, _) = await CreateAsync(admin, open, title: "متأخر", assignees: [first], dueDate: PastDue);
        var (archived, _, _) = await CreateAsync(admin, open, title: "مؤرشف", assignees: [first]);
        var (elsewhere, _, _) = await CreateAsync(admin, hidden, title: "مخفي", assignees: [first]);
        // Nobody of the department: in neither the archive nor the dashboard.
        await CreateAsync(admin, open, title: "بلا مكلَّف");

        await MoveAsync(admin, shared, "in_progress");
        await MoveAsync(admin, done, "in_progress", "in_review", "completed");
        await MoveAsync(admin, cancelled, "cancelled");
        var (_, etag) = await GetItemAsync(admin, archived);
        Assert.True((await SendAsync(admin, HttpMethod.Delete, $"/api/v1/work-items/{archived}", null, etag)).IsSuccessStatusCode);

        return new Scene(department, first, second, open, hidden, waiting, shared, done, cancelled, late, archived, elsewhere);
    }

    private static async Task<List<Guid>> ArchiveIdsAsync(HttpClient client, Guid department, string query = "") =>
        [.. (await ItemsAsync(client, $"/api/v1/departments/{department}/archive?pageSize=200&{query}")).Select(r => r.GetProperty("workItemId").GetGuid())];

    private static Task<JsonElement> StatsAsync(HttpClient client, Guid department, string query = "") =>
        GetPageAsync(client, $"/api/v1/departments/{department}/stats?{query}");

    private static int Number(JsonElement element, string name) => element.GetProperty(name).GetInt32();

    private static void AssertCounts(JsonElement stats, int total, int pending, int inProgress, int completed, int cancelled, int overdue)
    {
        Assert.Equal(
            (total, pending, inProgress, completed, cancelled, overdue),
            (Number(stats, "total"), Number(stats, "pending"), Number(stats, "inProgress"), Number(stats, "completed"),
                Number(stats, "cancelled"), Number(stats, "overdue")));
    }

    private static (int Total, int Completed, int Overdue) Entry(JsonElement stats, string list, string key, Guid id)
    {
        var row = stats.GetProperty(list).EnumerateArray().Single(r => r.GetProperty(key).GetGuid() == id);
        return (Number(row, "total"), Number(row, "completed"), Number(row, "overdue"));
    }

    [Fact]
    public async Task R9_R11_the_dashboard_counts_the_current_work_by_category_project_and_person()
    {
        using var admin = await factory.AdminClientAsync();
        var s = await SetUpAsync(admin);

        var stats = await StatsAsync(admin, s.Department);

        AssertCounts(stats, total: 6, pending: 3, inProgress: 1, completed: 1, cancelled: 1, overdue: 1);
        var byCategory = stats.GetProperty("byCategory");
        Assert.Equal(
            (3, 1, 0, 1, 1),
            (Number(byCategory, "not-started"), Number(byCategory, "active"), Number(byCategory, "blocked"), Number(byCategory, "done"),
                Number(byCategory, "cancelled")));
        Assert.Equal(2, stats.GetProperty("byProject").GetArrayLength());
        Assert.Equal((5, 1, 1), Entry(stats, "byProject", "projectId", s.Open));
        Assert.Equal((1, 0, 0), Entry(stats, "byProject", "projectId", s.Hidden));
        Assert.All(stats.GetProperty("byProject").EnumerateArray(), p => Assert.Equal("مشروع اختبار", p.GetProperty("projectName").GetString()));
        Assert.Equal(2, stats.GetProperty("byEmployee").GetArrayLength());
        Assert.Equal((5, 0, 1), Entry(stats, "byEmployee", "userId", s.First));
        Assert.Equal((2, 1, 0), Entry(stats, "byEmployee", "userId", s.Second));

        // Blocked work is in progress too.
        await MoveAsync(admin, s.Shared, "blocked");
        var blocked = await StatsAsync(admin, s.Department);
        AssertCounts(blocked, total: 6, pending: 3, inProgress: 1, completed: 1, cancelled: 1, overdue: 1);
        Assert.Equal(1, Number(blocked.GetProperty("byCategory"), "blocked"));

        // The filters.
        AssertCounts(await StatsAsync(admin, s.Department, $"projectId={s.Hidden}"), 1, 1, 0, 0, 0, 0);
        AssertCounts(await StatsAsync(admin, s.Department, "statusCategory=done,cancelled"), 2, 0, 0, 1, 1, 0);
        var second = await StatsAsync(admin, s.Department, $"assigneeId={s.Second}");
        AssertCounts(second, 2, 0, 1, 1, 0, 0);
        Assert.Equal(s.Second, Assert.Single(second.GetProperty("byEmployee").EnumerateArray()).GetProperty("userId").GetGuid());

        // An archived project leaves the dashboard, not the archive.
        var (_, etag) = await GetProjectAsync(admin, s.Hidden);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, HttpMethod.Post, $"/api/v1/projects/{s.Hidden}/archive", null, etag)).StatusCode);
        AssertCounts(await StatsAsync(admin, s.Department), 5, 2, 1, 1, 1, 1);
        Assert.Contains(s.Elsewhere, await ArchiveIdsAsync(admin, s.Department));
    }

    [Fact]
    public async Task R8_the_archive_lists_every_item_with_its_department_periods_and_filters_sorts_and_pages()
    {
        using var admin = await factory.AdminClientAsync();
        var s = await SetUpAsync(admin);

        var rows = await ItemsAsync(admin, $"/api/v1/departments/{s.Department}/archive");
        Assert.Equal(7, rows.Count);
        // Newest first without a sort.
        Assert.Equal(
            [s.Elsewhere, s.Archived, s.Late, s.Cancelled, s.Done, s.Shared, s.Waiting], rows.Select(r => r.GetProperty("workItemId").GetGuid()));

        JsonElement Row(Guid id) => rows.Single(r => r.GetProperty("workItemId").GetGuid() == id);
        var done = Row(s.Done);
        var (item, _) = await GetItemAsync(admin, s.Done);
        Assert.Equal(item.GetProperty("ref").GetString(), done.GetProperty("ref").GetString());
        Assert.Equal("منجز", done.GetProperty("title").GetString());
        Assert.Equal(s.Open, done.GetProperty("projectId").GetGuid());
        Assert.Equal("مشروع اختبار", done.GetProperty("projectName").GetString());
        Assert.Equal(item.GetProperty("typeId").GetGuid(), done.GetProperty("typeId").GetGuid());
        Assert.Equal(item.GetProperty("statusId").GetGuid(), done.GetProperty("statusId").GetGuid());
        Assert.Equal("done", done.GetProperty("statusCategory").GetString());
        Assert.Equal("high", done.GetProperty("priority").GetString());
        Assert.Equal(PastDue, done.GetProperty("dueDate").GetString());
        Assert.NotEqual(JsonValueKind.Null, done.GetProperty("completedAt").ValueKind);
        Assert.False(done.GetProperty("isOverdue").GetBoolean());
        Assert.True(done.GetProperty("canOpen").GetBoolean());
        Assert.True(Row(s.Late).GetProperty("isOverdue").GetBoolean());
        Assert.False(Row(s.Cancelled).GetProperty("isOverdue").GetBoolean());
        Assert.True(Row(s.Archived).GetProperty("isArchived").GetBoolean());
        Assert.Equal("not-started", Row(s.Waiting).GetProperty("statusCategory").GetString());
        var both = Row(s.Shared).GetProperty("assignees").EnumerateArray().ToList();
        Assert.Equal(new HashSet<Guid> { s.First, s.Second }, both.Select(a => a.GetProperty("userId").GetGuid()).ToHashSet());
        Assert.All(both, a =>
        {
            Assert.True(a.GetProperty("isCurrent").GetBoolean());
            Assert.Equal(JsonValueKind.Null, a.GetProperty("unassignedAt").ValueKind);
            Assert.NotEqual(default, a.GetProperty("assignedAt").GetDateTimeOffset());
        });

        Assert.DoesNotContain(s.Archived, await ArchiveIdsAsync(admin, s.Department, "includeArchived=false"));
        Assert.Equal([s.Done, s.Shared], await ArchiveIdsAsync(admin, s.Department, $"assigneeId={s.Second}"));
        Assert.Equal([s.Elsewhere], await ArchiveIdsAsync(admin, s.Department, $"projectId={s.Hidden}"));
        Assert.Equal([s.Cancelled, s.Done], await ArchiveIdsAsync(admin, s.Department, "statusCategory=done,cancelled"));
        Assert.Equal([s.Shared], await ArchiveIdsAsync(admin, s.Department, $"q={Uri.EscapeDataString("مشترك")}"));
        Assert.Equal([s.Done], await ArchiveIdsAsync(admin, s.Department, $"q={item.GetProperty("ref").GetString()!.ToLowerInvariant()}"));

        var byTitle = (await ItemsAsync(admin, $"/api/v1/departments/{s.Department}/archive?sort=title"))
            .Select(r => r.GetProperty("title").GetString()).ToList();
        var reversed = (await ItemsAsync(admin, $"/api/v1/departments/{s.Department}/archive?sort=title&desc=true"))
            .Select(r => r.GetProperty("title").GetString()).ToList();
        Assert.Equal(byTitle.AsEnumerable().Reverse(), reversed);
        foreach (var direction in new[] { "false", "true" })
        {
            // The one item with a completion time comes first either way.
            Assert.Equal(s.Done, (await ArchiveIdsAsync(admin, s.Department, $"sort=completedAt&desc={direction}"))[0]);
            Assert.Equal(7, (await ArchiveIdsAsync(admin, s.Department, $"sort=dueDate&desc={direction}")).Count);
            Assert.Equal(7, (await ArchiveIdsAsync(admin, s.Department, $"sort=status&desc={direction}")).Count);
            Assert.Equal(7, (await ArchiveIdsAsync(admin, s.Department, $"sort=ref&desc={direction}")).Count);
        }

        Assert.Equal(s.Waiting, (await ArchiveIdsAsync(admin, s.Department, "sort=createdAt"))[0]);
        var page = await GetPageAsync(admin, $"/api/v1/departments/{s.Department}/archive?page=2&pageSize=3");
        Assert.Equal(7, Number(page, "total"));
        Assert.Equal(3, page.GetProperty("items").GetArrayLength());
        Assert.Equal(s.Cancelled, page.GetProperty("items")[0].GetProperty("workItemId").GetGuid());
    }

    [Fact]
    public async Task R5_R8_R9_after_a_transfer_the_old_department_keeps_the_work_until_it_is_reassigned()
    {
        using var admin = await factory.AdminClientAsync();
        var s = await SetUpAsync(admin);
        var (next, _, _) = await CreateDepartmentAsync(admin);

        await MoveToAsync(admin, s.First, next);

        AssertCounts(await StatsAsync(admin, s.Department), 6, 3, 1, 1, 1, 1);
        Assert.Equal(7, (await ArchiveIdsAsync(admin, s.Department)).Count);
        AssertCounts(await StatsAsync(admin, next), 0, 0, 0, 0, 0, 0);
        Assert.Empty(await ArchiveIdsAsync(admin, next));

        // The overdue item goes to someone else: gone from the dashboard, kept in the archive with the closed period.
        var (item, etag) = await GetItemAsync(admin, s.Late);
        Assert.Equal(HttpStatusCode.OK, (await PutItemAsync(admin, s.Late, UpdateBody(item, assignees: []), etag)).StatusCode);

        AssertCounts(await StatsAsync(admin, s.Department), 5, 2, 1, 1, 1, 0);
        var rows = await ItemsAsync(admin, $"/api/v1/departments/{s.Department}/archive?assigneeId={s.First}");
        var late = rows.Single(r => r.GetProperty("workItemId").GetGuid() == s.Late);
        var period = Assert.Single(late.GetProperty("assignees").EnumerateArray());
        Assert.False(period.GetProperty("isCurrent").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, period.GetProperty("unassignedAt").ValueKind);

        // Assigned again after the transfer: the new department's, and the old row lists only its own period.
        var (again, againEtag) = await GetItemAsync(admin, s.Late);
        Assert.Equal(HttpStatusCode.OK, (await PutItemAsync(admin, s.Late, UpdateBody(again, assignees: [s.First]), againEtag)).StatusCode);
        AssertCounts(await StatsAsync(admin, next), 1, 1, 0, 0, 0, 1);
        AssertCounts(await StatsAsync(admin, s.Department), 5, 2, 1, 1, 1, 0);
        var old = (await ItemsAsync(admin, $"/api/v1/departments/{s.Department}/archive")).Single(r => r.GetProperty("workItemId").GetGuid() == s.Late);
        Assert.False(Assert.Single(old.GetProperty("assignees").EnumerateArray()).GetProperty("isCurrent").GetBoolean());
    }

    [Fact]
    public async Task R12_the_period_is_inclusive_and_falls_back_to_the_creation_and_last_change_days()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var person = await NewMemberAsync(admin, department);
        var (project, _) = await NewProjectAsync(admin);
        await AddMembersAsync(admin, project, "team_member", person);
        var created = await admin.PostAsJsonAsync(
            new Uri("/api/v1/work-items", UriKind.Relative),
            new { projectId = project, typeId = await TypeIdAsync(admin, "task"), title = "بتواريخ", startDate = "2031-03-10", dueDate = "2031-03-20", assigneeIds = new[] { person } });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var dated = (await ReadAsync(created)).GetProperty("id").GetGuid();

        async Task AssertPeriodAsync(string query, params Guid[] expected)
        {
            Assert.Equal(expected.ToHashSet(), (await ArchiveIdsAsync(admin, department, query)).ToHashSet());
            Assert.Equal(expected.Length, Number(await StatsAsync(admin, department, query), "total"));
        }

        await AssertPeriodAsync("from=2031-03-20", dated);
        await AssertPeriodAsync("from=2031-03-21");
        await AssertPeriodAsync("to=2031-03-10", dated);
        await AssertPeriodAsync("to=2031-03-09");
        await AssertPeriodAsync("from=2031-03-12&to=2031-03-12", dated);

        // Without dates, the item spans from the day it was made to the day it last changed, in the organization zone.
        var (undated, _, body) = await CreateAsync(admin, project, assignees: [person]);
        var day = RiyadhClock.DayOf(body.GetProperty("createdAt").GetDateTimeOffset());
        string Day(int offset) => day.AddDays(offset).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        await AssertPeriodAsync($"from={Day(0)}&to={Day(0)}", undated);
        await AssertPeriodAsync($"to={Day(-1)}");
        await AssertPeriodAsync($"from={Day(1)}&to={Day(2)}");

        foreach (var (query, field) in new[]
                 {
                     ("from=2031-03-02&to=2031-03-01", "to"), ("statusCategory=done,later", "statusCategory"),
                 })
        {
            foreach (var page in new[] { "archive", "stats" })
            {
                var invalid = await admin.GetAsync(new Uri($"/api/v1/departments/{department}/{page}?{query}", UriKind.Relative));
                Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
                Assert.True((await ProblemAsync(invalid)).Root.GetProperty("errors").TryGetProperty(field, out _), field);
            }
        }

        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(admin, $"/api/v1/departments/{department}/archive?sort=priority"));
    }

    [Fact]
    public async Task R13_rows_and_counts_follow_the_projects_the_caller_sees_unless_widened()
    {
        using var admin = await factory.AdminClientAsync();
        var s = await SetUpAsync(admin);
        var outsider = await UserWithAsync(factory, admin, null, Permissions.DepartmentsViewAll);

        Assert.Empty(await ArchiveIdsAsync(outsider.Client, s.Department));
        var nothing = await StatsAsync(outsider.Client, s.Department);
        AssertCounts(nothing, 0, 0, 0, 0, 0, 0);
        Assert.Equal(0, nothing.GetProperty("byProject").GetArrayLength());
        Assert.Equal(0, nothing.GetProperty("byEmployee").GetArrayLength());

        await AddMembersAsync(admin, s.Open, "viewer", outsider.Id);
        var seen = await ItemsAsync(outsider.Client, $"/api/v1/departments/{s.Department}/archive");
        Assert.Equal(6, seen.Count);
        Assert.All(seen, r =>
        {
            Assert.Equal(s.Open, r.GetProperty("projectId").GetGuid());
            Assert.True(r.GetProperty("canOpen").GetBoolean());
        });
        var partial = await StatsAsync(outsider.Client, s.Department);
        AssertCounts(partial, 5, 2, 1, 1, 1, 1);
        Assert.Equal(s.Open, Assert.Single(partial.GetProperty("byProject").EnumerateArray()).GetProperty("projectId").GetGuid());
        Assert.Equal((4, 0, 1), Entry(partial, "byEmployee", "userId", s.First));

        // A filter on a project the caller cannot see: empty, not an error.
        Assert.Empty(await ArchiveIdsAsync(outsider.Client, s.Department, $"projectId={s.Hidden}"));
        AssertCounts(await StatsAsync(outsider.Client, s.Department, $"projectId={s.Hidden}"), 0, 0, 0, 0, 0, 0);

        // The opt-in widening: every row and count, but only the member project opens.
        var widened = await UserWithAsync(factory, admin, null, Permissions.DepartmentsViewAll, Permissions.DepartmentsTasksView);
        await AddMembersAsync(admin, s.Open, "viewer", widened.Id);
        var all = await ItemsAsync(widened.Client, $"/api/v1/departments/{s.Department}/archive");
        Assert.Equal(7, all.Count);
        Assert.All(all, r => Assert.Equal(r.GetProperty("projectId").GetGuid() == s.Open, r.GetProperty("canOpen").GetBoolean()));
        var wide = await StatsAsync(widened.Client, s.Department);
        AssertCounts(wide, 6, 3, 1, 1, 1, 1);
        Assert.Equal((1, 0, 0), Entry(wide, "byProject", "projectId", s.Hidden));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(widened.Client, $"/api/v1/work-items/{s.Elsewhere}"));
    }

    [Fact]
    public async Task R13_a_system_denial_of_tasks_view_beats_the_widening_and_the_project_role()
    {
        using var admin = await factory.AdminClientAsync();
        var s = await SetUpAsync(admin);
        var (role, _) = await CreateRoleAsync(
            admin, Unique("denied"), RoleScope.System,
            [Permissions.DepartmentsViewAll, Permissions.DepartmentsTasksView], denied: [Permissions.TasksView]);
        var denied = await ReadyUserAsync(factory, admin, "denied", role);
        await AddMembersAsync(admin, s.Open, "viewer", denied.Id);

        Assert.Empty(await ArchiveIdsAsync(denied.Client, s.Department));
        Assert.Empty(await ArchiveIdsAsync(denied.Client, s.Department, $"projectId={s.Open}"));
        Assert.Equal(0, Number(await GetPageAsync(denied.Client, $"/api/v1/departments/{s.Department}/archive"), "total"));
        var stats = await StatsAsync(denied.Client, s.Department);
        AssertCounts(stats, 0, 0, 0, 0, 0, 0);
        Assert.All(stats.GetProperty("byCategory").EnumerateObject(), c => Assert.Equal(0, c.Value.GetInt32()));
        Assert.Equal(0, stats.GetProperty("byProject").GetArrayLength());
        Assert.Equal(0, stats.GetProperty("byEmployee").GetArrayLength());
    }

    [Fact]
    public async Task R13_a_row_opens_only_with_both_projects_view_and_tasks_view_in_its_project()
    {
        using var admin = await factory.AdminClientAsync();
        var s = await SetUpAsync(admin);
        var viewer = await UserWithAsync(factory, admin, null, Permissions.DepartmentsViewAll);
        var (tasksOnly, _) = await CreateRoleAsync(admin, Unique("tasksonly"), RoleScope.Project, [Permissions.TasksView]);
        await AddMembersWithRoleAsync(admin, s.Hidden, tasksOnly, viewer.Id);

        // The rows follow GET /work-items (tasks.view); opening one also needs the project to be visible.
        var row = Assert.Single(await ItemsAsync(viewer.Client, $"/api/v1/departments/{s.Department}/archive"));
        Assert.Equal(s.Elsewhere, row.GetProperty("workItemId").GetGuid());
        Assert.False(row.GetProperty("canOpen").GetBoolean());
        Assert.Single(await ItemsAsync(viewer.Client, $"/api/v1/work-items?projectId={s.Hidden}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(viewer.Client, $"/api/v1/work-items/{s.Elsewhere}"));
    }

    [Fact]
    public async Task R14_the_widening_opens_no_department_and_view_covers_only_the_own_one()
    {
        using var admin = await factory.AdminClientAsync();
        var (own, _, _) = await CreateDepartmentAsync(admin);
        var (other, _, _) = await CreateDepartmentAsync(admin);
        var viewer = await UserWithAsync(factory, admin, own, Permissions.DepartmentsView, Permissions.DepartmentsTasksView);
        var widenedOnly = await UserWithAsync(factory, admin, own, Permissions.DepartmentsTasksView, Permissions.DepartmentsManage);

        foreach (var page in new[] { "archive", "stats" })
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(viewer.Client, $"/api/v1/departments/{own}/{page}"));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(viewer.Client, $"/api/v1/departments/{other}/{page}"));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(widenedOnly.Client, $"/api/v1/departments/{own}/{page}"));
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(admin, $"/api/v1/departments/{Guid.NewGuid()}/{page}"));
        }
    }
}
