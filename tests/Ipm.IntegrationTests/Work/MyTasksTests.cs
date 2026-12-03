using System.Net;
using System.Text.Json;
using Ipm.Application.Common;
using Ipm.Domain.Identity;
using Ipm.IntegrationTests.Identity;
using Ipm.IntegrationTests.Infrastructure;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Organization.DepartmentApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;
using static Ipm.IntegrationTests.Work.WorkApi;

namespace Ipm.IntegrationTests.Work;

/// <summary>The scenarios of docs/modules/05c-my-tasks.md: GET /me/tasks, the caller's tasks across projects.</summary>
[Collection(ApiCollection.Name)]
public sealed class MyTasksTests(ApiFactory factory)
{
    private const string Url = "/api/v1/me/tasks";

    private static DateOnly Today => RiyadhClock.Today(TimeProvider.System);

    private static string Day(int offset) => Today.AddDays(offset).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<JsonElement> MineAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync(new Uri($"{Url}{(query.Length == 0 ? "" : "?" + query)}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    private static List<string> Titles(JsonElement body) =>
        [.. body.GetProperty("page").GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()!)];

    /// <summary>A signed-in user with no system role, a member (team member) of each project given.</summary>
    private async Task<TestUser> MemberOfAsync(HttpClient admin, params Guid[] projects)
    {
        var user = await ReadyUserAsync(factory, admin, "mine");
        foreach (var project in projects)
        {
            await AddMembersAsync(admin, project, "team_member", user.Id);
        }

        return user;
    }

    [Fact]
    public async Task Tasks_of_two_projects_appear_with_their_project_and_never_those_of_others_or_archived()
    {
        using var admin = await factory.AdminClientAsync();
        var (first, firstCode) = await NewProjectAsync(admin);
        var (second, secondCode) = await NewProjectAsync(admin);
        var me = await MemberOfAsync(admin, first, second);
        var fahad = await UserIdAsync(admin, "fahad");

        await CreateAsync(admin, first, title: "مني أولى", assignees: [me.Id]);
        await CreateAsync(admin, second, title: "مني ثانية", assignees: [me.Id]);
        await CreateAsync(admin, first, title: "لفهد فقط", assignees: [fahad]);
        await CreateAsync(admin, first, title: "بلا مسؤول");
        var (gone, goneEtag, _) = await CreateAsync(admin, first, title: "مؤرشفة", assignees: [me.Id]);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(admin, HttpMethod.Delete, $"/api/v1/work-items/{gone}", null, goneEtag)).StatusCode);

        var body = await MineAsync(me.Client);

        Assert.Equal(["مني أولى", "مني ثانية"], Titles(body).Order(StringComparer.Ordinal).ToList());
        var page = body.GetProperty("page");
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal(1, page.GetProperty("page").GetInt32());
        Assert.Equal(100, page.GetProperty("pageSize").GetInt32());
        var item = page.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("projectId").GetGuid() == first);
        Assert.Equal(firstCode, item.GetProperty("projectCode").GetString());
        Assert.False(string.IsNullOrEmpty(item.GetProperty("projectName").GetString()));
        Assert.Equal(item.GetProperty("ref").GetString()![..firstCode.Length], firstCode);
        Assert.True(item.TryGetProperty("statusCategory", out var category) && category.ValueKind == JsonValueKind.String);
        Assert.Equal("none", item.GetProperty("bucket").GetString());
        Assert.True(item.TryGetProperty("assigneeIds", out _));

        var summary = body.GetProperty("summary");
        Assert.Equal(2, summary.GetProperty("open").GetInt32());
        Assert.Equal(0, summary.GetProperty("done").GetInt32());
        var codes = summary.GetProperty("byProject").EnumerateArray().Select(p => p.GetProperty("code").GetString()!).ToList();
        Assert.Equal(new[] { firstCode, secondCode }.Order(StringComparer.Ordinal).ToList(), codes);

        // A user nobody assigned anything to has an empty list.
        var other = await MemberOfAsync(admin, first);
        var empty = await MineAsync(other.Client);
        Assert.Empty(Titles(empty));
        Assert.Equal(0, empty.GetProperty("summary").GetProperty("open").GetInt32());
        Assert.Equal(0, empty.GetProperty("summary").GetProperty("byProject").GetArrayLength());
    }

    [Fact]
    public async Task A_project_where_the_role_lost_tasks_view_is_left_out_of_the_list_and_the_summary()
    {
        using var admin = await factory.AdminClientAsync();
        var (visible, _) = await NewProjectAsync(admin);
        var (hidden, _) = await NewProjectAsync(admin);
        var me = await MemberOfAsync(admin, visible);
        var (noTasks, _) = await CreateRoleAsync(admin, Unique("notasks"), RoleScope.Project, [Permissions.ProjectsView]);
        await AddMembersWithRoleAsync(admin, hidden, noTasks, me.Id);
        await CreateAsync(admin, visible, title: "ظاهرة", assignees: [me.Id]);
        await CreateAsync(admin, hidden, title: "مخفية", assignees: [me.Id]);

        var body = await MineAsync(me.Client);

        Assert.Equal(["ظاهرة"], Titles(body));
        Assert.Equal(1, body.GetProperty("summary").GetProperty("open").GetInt32());
        Assert.Equal(visible, Assert.Single(body.GetProperty("summary").GetProperty("byProject").EnumerateArray()).GetProperty("projectId").GetGuid());
    }

    [Fact]
    public async Task Open_and_done_are_split_and_the_done_ones_come_newest_first_without_a_bucket()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var me = await MemberOfAsync(admin, project);

        await CreateAsync(admin, project, title: "مفتوحة", assignees: [me.Id], dueDate: Day(5));
        var (first, _, _) = await CreateAsync(admin, project, title: "أولى منجزة", assignees: [me.Id]);
        var (second, _, _) = await CreateAsync(admin, project, title: "ثانية منجزة", assignees: [me.Id]);
        var (third, thirdEtag, _) = await CreateAsync(admin, project, title: "ثالثة ملغاة", assignees: [me.Id]);
        await MoveAsync(admin, first, "in_progress", "in_review", "completed");
        await Task.Delay(50);
        await MoveAsync(admin, second, "in_progress", "in_review", "completed");
        Assert.Equal(HttpStatusCode.OK, (await TransitionItemAsync(admin, third, await StatusIdAsync(admin, "cancelled"), thirdEtag)).StatusCode);

        var open = await MineAsync(me.Client);
        Assert.Equal(["مفتوحة"], Titles(open));
        Assert.Equal(1, open.GetProperty("summary").GetProperty("open").GetInt32());
        Assert.Equal(3, open.GetProperty("summary").GetProperty("done").GetInt32());

        var done = await MineAsync(me.Client, "state=done");
        var titles = Titles(done);
        Assert.Equal(3, titles.Count);
        // The cancelled one has no completion time, so it sorts by its last change.
        Assert.True(titles.IndexOf("ثانية منجزة") < titles.IndexOf("أولى منجزة"));
        Assert.All(done.GetProperty("page").GetProperty("items").EnumerateArray(), i => Assert.Equal(JsonValueKind.Null, i.GetProperty("bucket").ValueKind));
        Assert.Equal(["cancelled", "done", "done"], done.GetProperty("page").GetProperty("items").EnumerateArray().Select(i => i.GetProperty("statusCategory").GetString()!).Order().ToList());
        Assert.Equal(1, done.GetProperty("summary").GetProperty("open").GetInt32());
    }

    [Fact]
    public async Task Buckets_and_summary_counts_follow_the_due_date_and_the_open_list_is_sorted_by_it()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var me = await MemberOfAsync(admin, project);
        var weekEnd = RiyadhClock.EndOfWeek(Today);
        var weekOffset = weekEnd.DayNumber - Today.DayNumber;

        await CreateAsync(admin, project, title: "بلا موعد", assignees: [me.Id]);
        await CreateAsync(admin, project, title: "لاحقاً", assignees: [me.Id], dueDate: Day(weekOffset + 1));
        await CreateAsync(admin, project, title: "اليوم", assignees: [me.Id], dueDate: Day(0));
        await CreateAsync(admin, project, title: "متأخرة قديمة", assignees: [me.Id], dueDate: Day(-10));
        await CreateAsync(admin, project, title: "متأخرة أمس", assignees: [me.Id], dueDate: Day(-1));
        if (weekOffset > 0)
        {
            await CreateAsync(admin, project, title: "هذا الأسبوع", assignees: [me.Id], dueDate: Day(weekOffset));
        }

        var body = await MineAsync(me.Client);

        var bucketOf = body.GetProperty("page").GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("title").GetString()!, i => i.GetProperty("bucket").GetString()!);
        Assert.Equal("none", bucketOf["بلا موعد"]);
        Assert.Equal("later", bucketOf["لاحقاً"]);
        Assert.Equal("today", bucketOf["اليوم"]);
        Assert.Equal("overdue", bucketOf["متأخرة قديمة"]);
        Assert.Equal("overdue", bucketOf["متأخرة أمس"]);

        var expected = new List<string> { "متأخرة قديمة", "متأخرة أمس", "اليوم" };
        if (weekOffset > 0)
        {
            Assert.Equal("week", bucketOf["هذا الأسبوع"]);
            expected.Add("هذا الأسبوع");
        }

        expected.AddRange(["لاحقاً", "بلا موعد"]);
        Assert.Equal(expected, Titles(body));

        var summary = body.GetProperty("summary");
        Assert.Equal(expected.Count, summary.GetProperty("open").GetInt32());
        Assert.Equal(2, summary.GetProperty("overdue").GetInt32());
        Assert.Equal(1, summary.GetProperty("dueToday").GetInt32());
        Assert.Equal(weekOffset > 0 ? 1 : 0, summary.GetProperty("dueThisWeek").GetInt32());
        Assert.Equal(0, summary.GetProperty("done").GetInt32());
    }

    [Fact]
    public async Task The_filters_narrow_the_list_but_never_the_summary_and_paging_follows_the_page_size()
    {
        using var admin = await factory.AdminClientAsync();
        var (first, _) = await NewProjectAsync(admin);
        var (second, _) = await NewProjectAsync(admin);
        var me = await MemberOfAsync(admin, first, second);

        await CreateAsync(admin, first, title: "الأولى", assignees: [me.Id], dueDate: Day(1));
        await CreateAsync(admin, first, title: "الثانية", assignees: [me.Id], dueDate: Day(2));
        await CreateAsync(admin, second, title: "فريدة", assignees: [me.Id], dueDate: Day(3));

        var byProject = await MineAsync(me.Client, $"projectId={second}");
        Assert.Equal(["فريدة"], Titles(byProject));
        Assert.Equal(1, byProject.GetProperty("page").GetProperty("total").GetInt32());
        Assert.Equal(3, byProject.GetProperty("summary").GetProperty("open").GetInt32());
        Assert.Equal(2, byProject.GetProperty("summary").GetProperty("byProject").GetArrayLength());

        Assert.Equal(["فريدة"], Titles(await MineAsync(me.Client, "q=" + Uri.EscapeDataString("فريد"))));
        Assert.Equal(3, (await MineAsync(me.Client, "priority=high,critical")).GetProperty("page").GetProperty("total").GetInt32());
        Assert.Empty(Titles(await MineAsync(me.Client, "priority=low")));

        var paged = await MineAsync(me.Client, "pageSize=2&page=2");
        Assert.Equal(["فريدة"], Titles(paged));
        Assert.Equal(3, paged.GetProperty("page").GetProperty("total").GetInt32());
        Assert.Equal(2, paged.GetProperty("page").GetProperty("pageSize").GetInt32());
        Assert.Equal(3, paged.GetProperty("summary").GetProperty("open").GetInt32());
    }

    [Fact]
    public async Task A_state_or_priority_that_does_not_exist_is_a_400_and_no_token_is_a_401()
    {
        using var admin = await factory.AdminClientAsync();
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(new Uri($"{Url}?state=later", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(new Uri($"{Url}?priority=urgent", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(new Uri(Url, UriKind.Relative))).StatusCode);
    }
}
