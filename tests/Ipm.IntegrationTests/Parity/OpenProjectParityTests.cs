using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ipm.IntegrationTests.Config;
using Ipm.IntegrationTests.Infrastructure;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;
using static Ipm.IntegrationTests.Work.WorkApi;

namespace Ipm.IntegrationTests.Parity;

/// <summary>Scenarios 1 to 14 of docs/modules/14-openproject-parity.md: the first phase of what OpenProject has and IPM did not.</summary>
[Collection(ApiCollection.Name)]
public sealed class OpenProjectParityTests(ApiFactory factory)
{
    private static Task<HttpResponseMessage> PutAsync(HttpClient client, string url, object body, EntityTagHeaderValue? etag) =>
        SendAsync(client, HttpMethod.Put, url, body, etag);

    private static async Task<string?> CodeOfAsync(HttpResponseMessage response) => (await ProblemAsync(response)).Code;

    private static async Task<HttpResponseMessage> SetParentAsync(HttpClient client, Guid project, Guid? parent)
    {
        var (_, etag) = await GetProjectAsync(client, project);
        return await PutAsync(client, $"/api/v1/projects/{project}/parent", new { parentId = parent }, etag);
    }

    private static async Task<HttpResponseMessage> ArchiveProjectAsync(HttpClient client, Guid project, bool archive = true)
    {
        var (_, etag) = await GetProjectAsync(client, project);
        return await SendAsync(client, HttpMethod.Post, $"/api/v1/projects/{project}/{(archive ? "archive" : "unarchive")}", null, etag);
    }

    private static async Task<HttpResponseMessage> SetPlanningAsync(HttpClient client, Guid item, object planning)
    {
        var (_, etag) = await GetItemAsync(client, item);
        return await PutAsync(client, $"/api/v1/work-items/{item}/planning", planning, etag);
    }

    private static object Planning(Guid? accountableId = null, Guid? versionId = null, decimal? estimateHours = null, decimal? remainingHours = null, int? progressPercent = null) =>
        new { accountableId, versionId, estimateHours, remainingHours, progressPercent };

    private static async Task<Guid> NewFieldAsync(HttpClient admin, string key, string type, bool multiple = false, bool required = false, object? options = null)
    {
        var response = await admin.PostAsJsonAsync(
            new Uri("/api/v1/project-fields", UriKind.Relative), new { key, label = key, type, multiple, required, options });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    private static string Key(string prefix) => $"{prefix}_{Guid.NewGuid():N}"[..20];

    private static async Task<(Guid Id, EntityTagHeaderValue ETag)> NewVersionAsync(HttpClient client, Guid project, string name, string status = "open")
    {
        var response = await client.PostAsJsonAsync(new Uri($"/api/v1/projects/{project}/versions", UriKind.Relative), new { name, status });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return ((await ReadAsync(response)).GetProperty("id").GetGuid(), response.Headers.ETag!);
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid item, params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent { HeaderEncodingSelector = (_, _) => Encoding.UTF8 };
        foreach (var (name, content) in files)
        {
            var part = new ByteArrayContent(content);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            part.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = "\"files\"", FileName = $"\"{name}\"" };
            form.Add(part);
        }

        return await client.PostAsync(new Uri($"/api/v1/work-items/{item}/attachments", UriKind.Relative), form);
    }

    private static async Task<List<JsonElement>> NotificationsAsync(HttpClient client, string kind, string reference) =>
        [.. (await GetAsync(client, "/api/v1/notifications?pageSize=100")).Body.GetProperty("items").EnumerateArray()
            .Where(n => n.GetProperty("kind").GetString() == kind && n.GetProperty("body").GetString()!.Contains(reference, StringComparison.Ordinal))];

    private static async Task SetProgressModeAsync(HttpClient admin, string mode)
    {
        var (_, etag) = await GetAsync(admin, "/api/v1/settings");
        var response = await SendAsync(admin, HttpMethod.Patch, "/api/v1/settings", new { progressMode = mode }, etag);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task SetStatusProgressAsync(HttpClient admin, string key, int? percent)
    {
        var status = await WorkflowApi.StatusByKeyAsync(admin, "work-item", key);
        var id = status.GetProperty("id").GetGuid();
        var (current, etag) = await GetAsync(admin, $"/api/v1/statuses/{id}");
        var response = await PutAsync(admin, $"/api/v1/statuses/{id}", new
        {
            name = current.GetProperty("name").GetString(),
            description = current.GetProperty("description").GetString(),
            color = current.GetProperty("color").GetString(),
            category = current.GetProperty("category").GetString(),
            progressPercent = percent,
        }, etag);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Scenario_01_R1_a_project_gets_a_parent_and_a_cycle_or_an_archived_parent_is_refused()
    {
        using var admin = await factory.AdminClientAsync();
        var (parent, _) = await NewProjectAsync(admin);
        var (child, _) = await NewProjectAsync(admin);

        Assert.Equal(HttpStatusCode.OK, (await SetParentAsync(admin, child, parent)).StatusCode);
        var (body, _) = await GetProjectAsync(admin, parent);
        Assert.Contains(body.GetProperty("children").EnumerateArray(), c => c.GetProperty("id").GetGuid() == child);
        Assert.Equal(1, body.GetProperty("childCount").GetInt32());
        var (childBody, _) = await GetProjectAsync(admin, child);
        Assert.Equal(parent, childBody.GetProperty("parentId").GetGuid());
        Assert.Equal("مشروع اختبار", childBody.GetProperty("parentName").GetString());

        var cycle = await SetParentAsync(admin, parent, child);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cycle.StatusCode);
        Assert.Equal("Project.ParentCycle", await CodeOfAsync(cycle));
        Assert.Equal("Project.ParentCycle", await CodeOfAsync(await SetParentAsync(admin, parent, parent)));

        var (archived, _) = await NewProjectAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await ArchiveProjectAsync(admin, archived)).StatusCode);
        Assert.Equal("Project.ParentArchived", await CodeOfAsync(await SetParentAsync(admin, child, archived)));

        // A member of the child without projects.edit on the parent cannot hang anything under it.
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        var top = await GetAsync(admin, $"/api/v1/projects?topLevel=true&pageSize=200");
        Assert.DoesNotContain(top.Body.GetProperty("items").EnumerateArray(), p => p.GetProperty("id").GetGuid() == child);
        var byParent = await GetAsync(admin, $"/api/v1/projects?parentId={parent}");
        Assert.Equal(child, byParent.Body.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await SetParentAsync(reem, child, null)).StatusCode);
    }

    [Fact]
    public async Task Scenario_02_R2_a_member_of_the_child_only_sees_the_parent_id_without_its_name()
    {
        using var admin = await factory.AdminClientAsync();
        var parent = (await CreateProjectAsync(admin)).Id;
        var (child, _) = await NewProjectAsync(admin); // reem is a member here only
        Assert.Equal(HttpStatusCode.OK, (await SetParentAsync(admin, child, parent)).StatusCode);

        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        var (body, _) = await GetProjectAsync(reem, child);
        Assert.Equal(parent, body.GetProperty("parentId").GetGuid());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("parentName").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await reem.GetAsync(new Uri($"/api/v1/projects/{parent}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Scenario_03_R3_a_parent_is_archived_after_its_children_and_a_child_cannot_come_back_under_an_archived_parent()
    {
        using var admin = await factory.AdminClientAsync();
        var (parent, _) = await NewProjectAsync(admin);
        var (child, childCode) = await NewProjectAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await SetParentAsync(admin, child, parent)).StatusCode);

        var refused = await ArchiveProjectAsync(admin, parent);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        var problem = await ProblemAsync(refused);
        Assert.Equal("Project.HasActiveChildren", problem.Code);
        Assert.Contains(childCode, problem.Detail, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.OK, (await ArchiveProjectAsync(admin, child)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ArchiveProjectAsync(admin, parent)).StatusCode);
        Assert.Equal("Project.ParentArchived", await CodeOfAsync(await ArchiveProjectAsync(admin, child, archive: false)));
    }

    [Fact]
    public async Task Scenario_04_R4_project_field_values_are_checked_against_their_definitions()
    {
        using var admin = await factory.AdminClientAsync();
        var departments = Key("dept");
        var sponsor = Key("sponsor");
        var target = Key("target");
        await NewFieldAsync(admin, departments, "select", multiple: true, options: new[] { new { value = "gis", label = "GIS" }, new { value = "fs", label = "Full Stack" } });
        await NewFieldAsync(admin, sponsor, "user", multiple: true);
        await NewFieldAsync(admin, target, "date");
        var (project, _) = await NewProjectAsync(admin);
        var reem = await UserIdAsync(admin, "reem");

        var (_, etag) = await GetProjectAsync(admin, project);
        var good = new Dictionary<string, object> { [departments] = new[] { "gis", "fs" }, [sponsor] = new[] { reem }, [target] = "2026-10-01" };
        var saved = await PutAsync(admin, $"/api/v1/projects/{project}/fields", new { fields = good }, etag);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var fields = (await ReadAsync(saved)).GetProperty("fields");
        Assert.Equal(["gis", "fs"], fields.GetProperty(departments).EnumerateArray().Select(v => v.GetString()));
        Assert.Equal("2026-10-01", fields.GetProperty(target).GetString());

        var bad = await PutAsync(admin, $"/api/v1/projects/{project}/fields", new { fields = new Dictionary<string, object> { [departments] = new[] { "nope" } } }, saved.Headers.ETag);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains($"fields.{departments}", (await bad.Content.ReadAsStringAsync()), StringComparison.Ordinal);

        var twice = await PutAsync(admin, $"/api/v1/projects/{project}/fields", new { fields = new Dictionary<string, object> { [departments] = new[] { "gis", "gis" } } }, saved.Headers.ETag);
        Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);

        // A required field blocks saving the fields, but not the ordinary update of the project.
        var required = Key("req");
        await NewFieldAsync(admin, required, "text", required: true);
        var missing = await PutAsync(admin, $"/api/v1/projects/{project}/fields", new { fields = good }, saved.Headers.ETag);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var (_, current) = await GetProjectAsync(admin, project);
        Assert.Equal(HttpStatusCode.OK, (await PutProjectAsync(admin, project, UpdateBody("اسم جديد"), current)).StatusCode);

        // Switch the required field off again so it does not bother the other scenarios.
        var all = (await GetAsync(admin, "/api/v1/project-fields")).Body.GetProperty("fields").EnumerateArray();
        var definition = all.Single(f => f.GetProperty("key").GetString() == required);
        var (_, fieldEtag) = await GetAsync(admin, "/api/v1/project-fields");
        _ = fieldEtag;
        var off = await PutAsync(admin, $"/api/v1/project-fields/{definition.GetProperty("id").GetGuid()}", new { label = required, required = false, active = false },
            new EntityTagHeaderValue($"\"{definition.GetProperty("version").GetUInt32()}\""));
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
    }

    [Fact]
    public async Task Scenario_05_R5_a_field_key_is_unique_and_neither_the_key_the_type_nor_a_used_option_change()
    {
        using var admin = await factory.AdminClientAsync();
        var key = Key("kind");
        var id = await NewFieldAsync(admin, key, "select", options: new[] { new { value = "a", label = "A" }, new { value = "b", label = "B" } });
        var duplicate = await admin.PostAsJsonAsync(new Uri("/api/v1/project-fields", UriKind.Relative), new { key, label = "x", type = "text" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var (project, _) = await NewProjectAsync(admin);
        var (_, etag) = await GetProjectAsync(admin, project);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(admin, $"/api/v1/projects/{project}/fields", new { fields = new Dictionary<string, object> { [key] = "a" } }, etag)).StatusCode);

        var definition = (await GetAsync(admin, "/api/v1/project-fields")).Body.GetProperty("fields").EnumerateArray().Single(f => f.GetProperty("id").GetGuid() == id);
        var version = new EntityTagHeaderValue($"\"{definition.GetProperty("version").GetUInt32()}\"");
        var retype = await PutAsync(admin, $"/api/v1/project-fields/{id}", new { label = "x", type = "text" }, version);
        Assert.Equal("ProjectField.KeyOrTypeImmutable", await CodeOfAsync(retype));
        var dropUsed = await PutAsync(admin, $"/api/v1/project-fields/{id}", new { label = "x", options = new[] { new { value = "b", label = "B" } } }, version);
        Assert.Equal("ProjectField.OptionInUse", await CodeOfAsync(dropUsed));
        var rename = await PutAsync(admin, $"/api/v1/project-fields/{id}", new { label = "x", options = new[] { new { value = "a", label = "أ" } } }, version);
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);

        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        var forbidden = await reem.PostAsJsonAsync(new Uri("/api/v1/project-fields", UriKind.Relative), new { key = Key("x"), label = "x", type = "text" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Scenario_06_R6_health_keeps_who_and_when_and_leaves_the_status_alone()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var (before, etag) = await GetProjectAsync(admin, project);

        var saved = await PutAsync(admin, $"/api/v1/projects/{project}/health", new { health = "at-risk", note = "تأخر المورد" }, etag);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var body = await ReadAsync(saved);
        Assert.Equal("at-risk", body.GetProperty("health").GetString());
        Assert.Equal("تأخر المورد", body.GetProperty("healthNote").GetString());
        Assert.Equal(await MyIdAsync(admin), body.GetProperty("healthUpdatedBy").GetGuid());
        Assert.Equal(before.GetProperty("statusId").GetGuid(), body.GetProperty("statusId").GetGuid());

        var wrong = await PutAsync(admin, $"/api/v1/projects/{project}/health", new { health = "great", note = "" }, saved.Headers.ETag);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
    }

    [Fact]
    public async Task Scenario_07_R7_R9_files_on_a_work_item_upload_list_play_and_delete()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        using var abdullah = await factory.SignedInClientAsync("abdullah", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var (item, _, _) = await CreateAsync(admin, project);

        // mp4 is not in the default extensions: the administrator allows it first (the import does the same).
        var (settings, settingsEtag) = await GetAsync(admin, "/api/v1/settings");
        var extensions = settings.GetProperty("attachmentExtensions").EnumerateArray().Select(e => e.GetString()!).ToList();
        if (!extensions.Contains("mp4"))
        {
            extensions.Add("mp4");
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, HttpMethod.Patch, "/api/v1/settings", new { attachmentExtensions = extensions }, settingsEtag)).StatusCode);
        }

        var video = Enumerable.Range(0, 1000).Select(i => (byte)(i % 251)).ToArray();
        var uploaded = await UploadAsync(reem, item, ("تقرير.pdf", Encoding.UTF8.GetBytes("%PDF-1.4")), ("66.mp4", video));
        Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
        var files = (await ReadAsync(uploaded)).EnumerateArray().ToList();
        Assert.Equal(["تقرير.pdf", "66.mp4"], files.Select(f => f.GetProperty("fileName").GetString()));

        var listed = (await GetAsync(reem, $"/api/v1/work-items/{item}/attachments")).Body.EnumerateArray().ToList();
        Assert.Equal(2, listed.Count);
        Assert.Equal(2, (await GetItemAsync(reem, item)).Body.GetProperty("attachmentCount").GetInt32());

        var videoId = files[1].GetProperty("id").GetGuid();
        var ranged = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/work-items/{item}/attachments/{videoId}?inline=true");
        ranged.Headers.Range = new RangeHeaderValue(0, 99);
        var part = await reem.SendAsync(ranged);
        Assert.Equal(HttpStatusCode.PartialContent, part.StatusCode);
        Assert.Equal("video/mp4", part.Content.Headers.ContentType?.MediaType);
        Assert.Equal(video[..100], await part.Content.ReadAsByteArrayAsync());

        var tooMany = await UploadAsync(reem, item, [.. Enumerable.Range(0, 11).Select(i => ($"f{i}.txt", new byte[] { 1 }))]);
        Assert.Equal("Attachment.TooMany", await CodeOfAsync(tooMany));
        Assert.Equal(HttpStatusCode.Forbidden, (await abdullah.GetAsync(new Uri($"/api/v1/work-items/{item}/attachments/{videoId}", UriKind.Relative))).StatusCode);

        // The uploader removes their own file without files.delete; someone else's file needs it.
        var pdfId = files[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await reem.DeleteAsync(new Uri($"/api/v1/work-items/{item}/attachments/{pdfId}", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reem.GetAsync(new Uri($"/api/v1/work-items/{item}/attachments/{pdfId}", UriKind.Relative))).StatusCode);
        var adminFile = (await ReadAsync(await UploadAsync(admin, item, ("a.txt", new byte[] { 1 })))).EnumerateArray().Single().GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await reem.DeleteAsync(new Uri($"/api/v1/work-items/{item}/attachments/{adminFile}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Scenario_08_R10_the_accountable_is_an_active_member_and_needs_tasks_assign()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var (item, _, _) = await CreateAsync(admin, project);
        var reem = await UserIdAsync(admin, "reem");

        Assert.Equal(HttpStatusCode.OK, (await SetPlanningAsync(admin, item, Planning(accountableId: reem))).StatusCode);
        var filtered = await GetAsync(admin, $"/api/v1/work-items?projectId={project}&accountableId={reem}");
        Assert.Equal(item, filtered.Body.GetProperty("items")[0].GetProperty("id").GetGuid());

        var outsider = await UserIdAsync(admin, "mona");
        Assert.Equal("WorkItem.AccountableInvalid", await CodeOfAsync(await SetPlanningAsync(admin, item, Planning(accountableId: outsider))));

        using var fahad = await factory.SignedInClientAsync("fahad", ApiFactory.DemoPassword); // team member: tasks.edit, no tasks.assign
        Assert.Equal(HttpStatusCode.Forbidden, (await SetPlanningAsync(fahad, item, Planning(accountableId: null))).StatusCode);
    }

    [Fact]
    public async Task Scenario_09_R11_R12_watchers_follow_without_touching_the_etag_and_are_told_about_comments_and_moves()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        using var fahad = await factory.SignedInClientAsync("fahad", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var (item, etag, body) = await CreateAsync(admin, project, assignees: [await MyIdAsync(admin)]);
        var reference = body.GetProperty("ref").GetString()!;

        var watchers = (await GetAsync(admin, $"/api/v1/work-items/{item}/watchers")).Body.EnumerateArray().ToList();
        Assert.Equal(await MyIdAsync(admin), watchers.Single().GetProperty("userId").GetGuid()); // the author follows what they create

        Assert.Equal(HttpStatusCode.NoContent, (await fahad.PostAsync(new Uri($"/api/v1/work-items/{item}/watch", UriKind.Relative), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await fahad.PostAsync(new Uri($"/api/v1/work-items/{item}/watch", UriKind.Relative), null)).StatusCode);
        var (after, afterEtag) = await GetItemAsync(fahad, item);
        Assert.Equal(etag, afterEtag);
        Assert.True(after.GetProperty("isWatching").GetBoolean());
        Assert.Equal(2, after.GetProperty("watcherCount").GetInt32());
        var mine = await GetAsync(fahad, $"/api/v1/work-items?projectId={project}&watchedByMe=true");
        Assert.Equal(item, mine.Body.GetProperty("items").EnumerateArray().Single().GetProperty("id").GetGuid());

        var comment = await reem.PostAsJsonAsync(new Uri("/api/v1/comments", UriKind.Relative), new { subjectType = "work-item", subjectId = item, body = "ملاحظة" });
        Assert.Equal(HttpStatusCode.Created, comment.StatusCode);
        Assert.Single(await NotificationsAsync(fahad, "work-item.commented", reference));
        Assert.Empty(await NotificationsAsync(reem, "work-item.commented", reference));

        await MoveAsync(admin, item, "in_progress");
        Assert.Single(await NotificationsAsync(fahad, "work-item.status-changed", reference));

        Assert.Equal(HttpStatusCode.NoContent, (await fahad.DeleteAsync(new Uri($"/api/v1/work-items/{item}/watch", UriKind.Relative))).StatusCode);
        Assert.False((await GetItemAsync(fahad, item)).Body.GetProperty("isWatching").GetBoolean());

        var outsider = await UserIdAsync(admin, "mona");
        var refused = await PutAsync(admin, $"/api/v1/work-items/{item}/watchers", new { userIds = new[] { outsider } }, null);
        Assert.Equal("WorkItem.WatchersInvalid", await CodeOfAsync(refused));
        var reemId = await UserIdAsync(admin, "reem");
        var set = await PutAsync(admin, $"/api/v1/work-items/{item}/watchers", new { userIds = new[] { reemId } }, null);
        Assert.True(set.StatusCode == HttpStatusCode.OK, await set.Content.ReadAsStringAsync());
        Assert.Equal(reemId, (await ReadAsync(set)).EnumerateArray().Single().GetProperty("userId").GetGuid());
    }

    [Fact]
    public async Task Scenario_10_12_R13_R15_hours_are_checked_and_a_parent_adds_up_its_children()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var (item, _, _) = await CreateAsync(admin, project);

        Assert.Equal("WorkItem.HoursInvalid", await CodeOfAsync(await SetPlanningAsync(admin, item, Planning(estimateHours: 4, remainingHours: 6))));
        Assert.Equal("WorkItem.HoursInvalid", await CodeOfAsync(await SetPlanningAsync(admin, item, Planning(estimateHours: -1))));
        var saved = await SetPlanningAsync(admin, item, Planning(estimateHours: 12.5m, progressPercent: 35));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(12.5m, (await ReadAsync(saved)).GetProperty("estimateHours").GetDecimal());

        var (parent, _, _) = await CreateAsync(admin, project, "feature");
        var (first, _, _) = await CreateAsync(admin, project, "task", parentId: parent);
        var (second, _, _) = await CreateAsync(admin, project, "task", parentId: parent);
        Assert.Equal(HttpStatusCode.OK, (await SetPlanningAsync(admin, first, Planning(estimateHours: 4, progressPercent: 100))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SetPlanningAsync(admin, second, Planning(estimateHours: 6, progressPercent: 50))).StatusCode);
        var totals = (await GetItemAsync(admin, parent)).Body.GetProperty("totals");
        Assert.Equal(10m, totals.GetProperty("estimateHours").GetDecimal());
        Assert.Equal(70, totals.GetProperty("progressPercent").GetInt32());
    }

    [Fact]
    public async Task Scenario_11_R14_progress_follows_the_status_when_the_setting_says_so()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var (item, _, _) = await CreateAsync(admin, project, assignees: [await MyIdAsync(admin)]); // the standard workflow wants an assignee to start
        Assert.Equal(HttpStatusCode.OK, (await SetPlanningAsync(admin, item, Planning(progressPercent: 35))).StatusCode);

        try
        {
            await SetStatusProgressAsync(admin, "in_progress", 40);
            await SetProgressModeAsync(admin, "status");

            await MoveAsync(admin, item, "in_progress");
            Assert.Equal(40, (await GetItemAsync(admin, item)).Body.GetProperty("progressPercent").GetInt32());
            Assert.Equal("WorkItem.ProgressIsStatusBased", await CodeOfAsync(await SetPlanningAsync(admin, item, Planning(progressPercent: 90))));
            Assert.Equal(HttpStatusCode.OK, (await SetPlanningAsync(admin, item, Planning(estimateHours: 3, progressPercent: 40))).StatusCode);
        }
        finally
        {
            await SetProgressModeAsync(admin, "manual");
            await SetStatusProgressAsync(admin, "in_progress", null);
        }
    }

    [Fact]
    public async Task Scenario_13_R16_R18_versions_are_unique_per_project_take_open_work_and_are_not_deleted_while_used()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var (other, _) = await NewProjectAsync(admin);
        var (version, _) = await NewVersionAsync(admin, project, "1.0.4");
        var duplicate = await admin.PostAsJsonAsync(new Uri($"/api/v1/projects/{project}/versions", UriKind.Relative), new { name = "1.0.4" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var (item, _, _) = await CreateAsync(admin, project);
        Assert.Equal(HttpStatusCode.OK, (await SetPlanningAsync(admin, item, Planning(versionId: version))).StatusCode);
        var listed = (await GetAsync(admin, $"/api/v1/projects/{project}/versions")).Body.EnumerateArray().Single();
        Assert.Equal(1, listed.GetProperty("workItemCount").GetInt32());
        Assert.Equal(0, listed.GetProperty("percent").GetInt32());

        var (foreign, _) = await NewVersionAsync(admin, other, "2.0");
        Assert.Equal("WorkItem.VersionInvalid", await CodeOfAsync(await SetPlanningAsync(admin, item, Planning(versionId: foreign))));
        var (closed, _) = await NewVersionAsync(admin, project, "0.9", "closed");
        Assert.Equal("WorkItem.VersionNotOpen", await CodeOfAsync(await SetPlanningAsync(admin, item, Planning(versionId: closed))));

        var (_, versionEtag) = await CurrentVersionAsync(admin, project, version);
        var delete = await SendAsync(admin, HttpMethod.Delete, $"/api/v1/versions/{version}", null, versionEtag);
        Assert.Equal("Version.InUse", await CodeOfAsync(delete));

        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        var forbidden = await reem.PostAsJsonAsync(new Uri($"/api/v1/projects/{project}/versions", UriKind.Relative), new { name = "x" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Scenario_14_stale_or_missing_etags_are_refused_on_the_new_writes()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, etag) = await CreateProjectAsync(admin);
        var (_, fresh) = await GetProjectAsync(admin, project);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(admin, $"/api/v1/projects/{project}/health", new { health = "on-track", note = "" }, fresh)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await PutAsync(admin, $"/api/v1/projects/{project}/health", new { health = "on-track", note = "" }, fresh)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await PutAsync(admin, $"/api/v1/projects/{project}/parent", new { parentId = (Guid?)null }, null)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await PutAsync(admin, $"/api/v1/projects/{project}/fields", new { fields = new { } }, null)).StatusCode);
        _ = etag;

        var (work, _) = await NewProjectAsync(admin);
        var (item, itemEtag, _) = await CreateAsync(admin, work);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(admin, $"/api/v1/work-items/{item}/planning", Planning(estimateHours: 1), itemEtag)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await PutAsync(admin, $"/api/v1/work-items/{item}/planning", Planning(estimateHours: 2), itemEtag)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await PutAsync(admin, $"/api/v1/work-items/{item}/planning", Planning(), null)).StatusCode);
    }

    private static async Task<(JsonElement Body, EntityTagHeaderValue ETag)> CurrentVersionAsync(HttpClient client, Guid project, Guid version)
    {
        var body = (await GetAsync(client, $"/api/v1/projects/{project}/versions")).Body.EnumerateArray().Single(v => v.GetProperty("id").GetGuid() == version);
        return (body, new EntityTagHeaderValue($"\"{body.GetProperty("version").GetUInt32()}\""));
    }
}
