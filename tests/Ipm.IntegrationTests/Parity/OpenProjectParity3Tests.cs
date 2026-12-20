using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ipm.Domain.Identity;
using Ipm.IntegrationTests.Infrastructure;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;
using static Ipm.IntegrationTests.Work.WorkApi;

namespace Ipm.IntegrationTests.Parity;

/// <summary>Scenarios 1 to 10 of docs/modules/16-openproject-parity-3.md.</summary>
[Collection(ApiCollection.Name)]
public sealed class OpenProjectParity3Tests(ApiFactory factory)
{
    private const string StartsAt = "2026-12-28T07:00:00Z";

    private static async Task<string?> CodeOfAsync(HttpResponseMessage response) => (await ProblemAsync(response)).Code;

    private static Task<HttpResponseMessage> NewMeetingAsync(HttpClient client, Guid project, string title, int duration = 60, params Guid[] participantIds) =>
        client.PostAsJsonAsync(
            new Uri($"/api/v1/projects/{project}/meetings", UriKind.Relative),
            new { title, location = "قاعة 1", startsAt = StartsAt, durationMinutes = duration, participantIds });

    private static async Task<List<JsonElement>> NotificationsAsync(HttpClient client, string kind, string text) =>
        [.. (await GetAsync(client, "/api/v1/notifications?pageSize=100")).Body.GetProperty("items").EnumerateArray()
            .Where(n => n.GetProperty("kind").GetString() == kind && n.GetProperty("body").GetString()!.Contains(text, StringComparison.Ordinal))];

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid document, string name, byte[] content)
    {
        using var form = new MultipartFormDataContent { HeaderEncodingSelector = (_, _) => Encoding.UTF8 };
        var part = new ByteArrayContent(content);
        part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        part.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = "\"files\"", FileName = $"\"{name}\"" };
        form.Add(part);
        return await client.PostAsync(new Uri($"/api/v1/documents/{document}/attachments", UriKind.Relative), form);
    }

    private static async Task SetMembersAsync(HttpClient admin, Guid project, params (Guid User, Guid Role)[] extra)
    {
        var (body, etag) = await GetProjectAsync(admin, project);
        var members = body.GetProperty("members").EnumerateArray()
            .Select(m => (m.GetProperty("userId").GetGuid(), m.GetProperty("roleId").GetGuid())).Concat(extra).ToArray();
        Assert.Equal(HttpStatusCode.OK, (await PutMembersAsync(admin, project, MembersBody(members), etag)).StatusCode);
    }

    [Fact]
    public async Task Scenario_1_R1_R3_meetings_invite_members_and_only_the_invited_see_them_without_meetings_view()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        using var noura = await factory.SignedInClientAsync("noura", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var (plain, _) = await CreateRoleAsync(admin, Unique("بلا اجتماعات "), RoleScope.Project, [Permissions.ProjectsView, Permissions.TasksView]);
        var nouraId = await UserIdAsync(admin, "noura");
        await SetMembersAsync(admin, project, (nouraId, plain));

        var title = $"اجتماع {Guid.NewGuid():N}"[..20];
        var created = await NewMeetingAsync(admin, project, title, 60, await UserIdAsync(admin, "reem"), nouraId);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.ETag);
        var meeting = await ReadAsync(created);
        Assert.Equal(2, meeting.GetProperty("participants").GetArrayLength());
        Assert.Single(await NotificationsAsync(reem, "meeting.invited", title));
        Assert.Single(await NotificationsAsync(noura, "meeting.invited", title));

        Assert.Equal("Meeting.Invalid", await CodeOfAsync(await NewMeetingAsync(admin, project, "مدة صفر", 0)));
        var outsider = await NewMeetingAsync(admin, project, "غريب", 30, await UserIdAsync(admin, "khaled"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, outsider.StatusCode);
        Assert.Equal("Meeting.ParticipantsInvalid", await CodeOfAsync(outsider));

        // R3: noura's role has no meetings.view: she sees the meeting she is invited to, and nothing else.
        var other = await ReadAsync(await NewMeetingAsync(admin, project, "بدون نورة"));
        var id = meeting.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await noura.GetAsync(new Uri($"/api/v1/meetings/{id}", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await noura.GetAsync(new Uri($"/api/v1/meetings/{other.GetProperty("id").GetGuid()}", UriKind.Relative))).StatusCode);
        var listed = (await GetAsync(noura, $"/api/v1/meetings?projectId={project}")).Body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal([id], listed.Select(m => m.GetProperty("id").GetGuid()));
        Assert.True(listed[0].GetProperty("isInvited").GetBoolean());
        Assert.Equal(2, (await GetAsync(reem, $"/api/v1/meetings?projectId={project}")).Body.GetProperty("total").GetInt32());

        // The days of the filter are whole days in the organization time zone (10:00 Riyadh on the 28th).
        Assert.Equal(2, (await GetAsync(reem, $"/api/v1/meetings?projectId={project}&from=2026-12-28&to=2026-12-28")).Body.GetProperty("total").GetInt32());
        Assert.Equal(0, (await GetAsync(reem, $"/api/v1/meetings?projectId={project}&from=2026-12-29")).Body.GetProperty("total").GetInt32());

        // The full list: reem attended, noura is left out (removed), fahad is new and is told.
        var (_, etag) = await GetAsync(admin, $"/api/v1/meetings/{id}");
        var fahadId = await UserIdAsync(admin, "fahad");
        var participants = new
        {
            participants = new object[] { new { userId = await UserIdAsync(admin, "reem"), invited = true, attended = true }, new { userId = fahadId, invited = true } },
        };
        var set = await SendAsync(admin, HttpMethod.Put, $"/api/v1/meetings/{id}/participants", participants, etag);
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var list = (await ReadAsync(set)).GetProperty("participants").EnumerateArray().ToList();
        Assert.Equal(2, list.Count);
        Assert.DoesNotContain(list, p => p.GetProperty("userId").GetGuid() == nouraId);
        Assert.True(list.Single(p => p.GetProperty("userId").GetGuid() != fahadId).GetProperty("attended").GetBoolean());
        using var fahad = await factory.SignedInClientAsync("fahad", ApiFactory.DemoPassword);
        Assert.Single(await NotificationsAsync(fahad, "meeting.invited", title));
        Assert.Equal(HttpStatusCode.NotFound, (await noura.GetAsync(new Uri($"/api/v1/meetings/{id}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Scenario_2_R4_R5_the_agenda_is_checked_ordered_and_frozen_by_closing()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var (elsewhere, _) = await NewProjectAsync(admin);
        var (foreignItem, _, _) = await CreateAsync(admin, elsewhere);
        var (ownItem, _, _) = await CreateAsync(admin, project);
        var created = await NewMeetingAsync(admin, project, "جدول أعمال");
        var id = (await ReadAsync(created)).GetProperty("id").GetGuid();
        var url = $"/api/v1/meetings/{id}";

        var foreign = await SendAsync(admin, HttpMethod.Post, $"{url}/agenda-items", new { workItemId = foreignItem }, created.Headers.ETag);
        Assert.Equal("Meeting.AgendaInvalid", await CodeOfAsync(foreign));

        var first = await SendAsync(admin, HttpMethod.Post, $"{url}/agenda-items", new { title = "بند أول", notes = "ملاحظة", durationMinutes = 10 }, created.Headers.ETag);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var second = await SendAsync(admin, HttpMethod.Post, $"{url}/agenda-items", new { workItemId = ownItem }, first.Headers.ETag);
        var agenda = (await ReadAsync(second)).GetProperty("agenda").EnumerateArray().ToList();
        Assert.False(string.IsNullOrEmpty(agenda[1].GetProperty("workItemRef").GetString()));
        var (a, b) = (agenda[0].GetProperty("id").GetGuid(), agenda[1].GetProperty("id").GetGuid());

        Assert.Equal("Meeting.AgendaInvalid", await CodeOfAsync(await SendAsync(admin, HttpMethod.Put, $"{url}/agenda-items/order", new { ids = new[] { a } }, second.Headers.ETag)));
        var ordered = await SendAsync(admin, HttpMethod.Put, $"{url}/agenda-items/order", new { ids = new[] { b, a } }, second.Headers.ETag);
        Assert.Equal(HttpStatusCode.OK, ordered.StatusCode);
        Assert.Equal([b, a], (await ReadAsync(ordered)).GetProperty("agenda").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()));

        var closed = await SendAsync(admin, HttpMethod.Post, $"{url}/close", null, ordered.Headers.ETag);
        Assert.Equal("closed", (await ReadAsync(closed)).GetProperty("state").GetString());
        var retitle = await SendAsync(admin, HttpMethod.Put, url, new { title = "عنوان آخر", startsAt = StartsAt, durationMinutes = 60 }, closed.Headers.ETag);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, retitle.StatusCode);
        Assert.Equal("Meeting.Closed", await CodeOfAsync(retitle));
        var outcome = await SendAsync(admin, HttpMethod.Put, $"{url}/agenda-items/{a}", new { title = "بند أول", notes = "ملاحظة", durationMinutes = 10, outcome = "تقرّر" }, closed.Headers.ETag);
        Assert.Equal(HttpStatusCode.OK, outcome.StatusCode);
        Assert.Equal("تقرّر", (await ReadAsync(outcome)).GetProperty("agenda").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == a).GetProperty("outcome").GetString());

        var reopened = await SendAsync(admin, HttpMethod.Post, $"{url}/reopen", null, outcome.Headers.ETag);
        Assert.Equal("open", (await ReadAsync(reopened)).GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, HttpMethod.Put, url, new { title = "عنوان آخر", startsAt = StartsAt, durationMinutes = 60 }, reopened.Headers.ETag)).StatusCode);
    }

    [Fact]
    public async Task Scenario_3_R6_R7_documents_take_the_default_type_keep_files_and_are_deleted_softly()
    {
        using var admin = await factory.AdminClientAsync();
        using var abdullah = await factory.SignedInClientAsync("abdullah", ApiFactory.DemoPassword); // a viewer in NewProjectAsync
        var (project, _) = await NewProjectAsync(admin);

        var created = await admin.PostAsJsonAsync(new Uri($"/api/v1/projects/{project}/documents", UriKind.Relative), new { title = "مواصفات", body = "النص" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var document = await ReadAsync(created);
        var id = document.GetProperty("id").GetGuid();
        var defaultType = (await GetAsync(admin, "/api/v1/document-types")).Body.EnumerateArray().Single(t => t.GetProperty("isDefault").GetBoolean());
        Assert.Equal(defaultType.GetProperty("id").GetGuid(), document.GetProperty("typeId").GetGuid());

        var bytes = Encoding.UTF8.GetBytes("محتوى المرفق");
        var uploaded = await UploadAsync(admin, id, "ملاحظات.txt", bytes);
        Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
        var attachment = (await ReadAsync(uploaded)).EnumerateArray().Single();
        Assert.Equal(bytes.Length, attachment.GetProperty("sizeBytes").GetInt64());
        var download = await abdullah.GetAsync(new Uri($"/api/v1/documents/{id}/attachments/{attachment.GetProperty("id").GetGuid()}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(bytes, await download.Content.ReadAsByteArrayAsync());

        var (read, etag) = await GetAsync(abdullah, $"/api/v1/documents/{id}");
        Assert.Equal(1, read.GetProperty("attachmentCount").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(abdullah, HttpMethod.Put, $"/api/v1/documents/{id}", new { title = "قارئ" }, etag)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(admin, HttpMethod.Delete, $"/api/v1/documents/{id}", null, etag)).StatusCode);
        Assert.DoesNotContain((await GetAsync(admin, $"/api/v1/projects/{project}/documents")).Body.EnumerateArray(), d => d.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(new Uri($"/api/v1/documents/{id}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Scenario_4_R8_document_type_names_are_unique_and_there_is_one_default()
    {
        using var admin = await factory.AdminClientAsync();
        var name = $"نوع {Guid.NewGuid():N}"[..12];
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(new Uri("/api/v1/document-types", UriKind.Relative), new { name, sortOrder = 9 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(new Uri("/api/v1/document-types", UriKind.Relative), new { name })).StatusCode);

        var before = (await GetAsync(admin, "/api/v1/document-types")).Body.EnumerateArray().Single(t => t.GetProperty("isDefault").GetBoolean());
        var second = await admin.PostAsJsonAsync(new Uri("/api/v1/document-types", UriKind.Relative), new { name = name + "2", isDefault = true });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var defaults = (await GetAsync(admin, "/api/v1/document-types")).Body.EnumerateArray().Where(t => t.GetProperty("isDefault").GetBoolean()).ToList();
        Assert.Equal(name + "2", defaults.Single().GetProperty("name").GetString());

        // The old default comes back (one default again), so the other scenarios see the seeded one.
        var oldId = before.GetProperty("id").GetGuid();
        var current = (await GetAsync(admin, "/api/v1/document-types")).Body.EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == oldId);
        var restored = await SendAsync(admin, HttpMethod.Put, $"/api/v1/document-types/{oldId}",
            new { name = current.GetProperty("name").GetString(), sortOrder = current.GetProperty("sortOrder").GetInt32(), active = true, isDefault = true },
            new EntityTagHeaderValue($"\"{current.GetProperty("version").GetUInt32()}\""));
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        Assert.Single((await GetAsync(admin, "/api/v1/document-types")).Body.EnumerateArray(), t => t.GetProperty("isDefault").GetBoolean());
    }

    [Fact]
    public async Task Scenario_5_R9_private_views_stay_private_and_public_ones_need_views_publish()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        using var fahad = await factory.SignedInClientAsync("fahad", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var state = new { status = "open", columns = new[] { "ref", "title" } };

        var mine = await reem.PostAsJsonAsync(new Uri("/api/v1/views", UriKind.Relative), new { name = "مفتوحتي", projectId = project, isPublic = false, state });
        Assert.Equal(HttpStatusCode.Created, mine.StatusCode);
        var mineId = (await ReadAsync(mine)).GetProperty("id").GetGuid();
        Assert.DoesNotContain((await GetAsync(fahad, $"/api/v1/views?projectId={project}")).Body.EnumerateArray(), v => v.GetProperty("id").GetGuid() == mineId);
        var own = (await GetAsync(reem, $"/api/v1/views?projectId={project}")).Body.EnumerateArray().Single(v => v.GetProperty("id").GetGuid() == mineId);
        Assert.True(own.GetProperty("isMine").GetBoolean());
        Assert.True(own.GetProperty("canEdit").GetBoolean());
        Assert.Equal("open", own.GetProperty("state").GetProperty("status").GetString());

        // A private view saved without a project shows in every listing of its owner.
        var loose = await reem.PostAsJsonAsync(new Uri("/api/v1/views", UriKind.Relative), new { name = "كل شي", isPublic = false, state });
        var looseId = (await ReadAsync(loose)).GetProperty("id").GetGuid();
        Assert.Contains((await GetAsync(reem, $"/api/v1/views?projectId={project}")).Body.EnumerateArray(), v => v.GetProperty("id").GetGuid() == looseId);
        Assert.Contains((await GetAsync(reem, "/api/v1/views")).Body.EnumerateArray(), v => v.GetProperty("id").GetGuid() == mineId);

        var refused = await fahad.PostAsJsonAsync(new Uri("/api/v1/views", UriKind.Relative), new { name = "عام", projectId = project, isPublic = true, state });
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);

        var shared = await admin.PostAsJsonAsync(new Uri("/api/v1/views", UriKind.Relative), new { name = "للفريق", projectId = project, isPublic = true, state });
        Assert.Equal(HttpStatusCode.Created, shared.StatusCode);
        var sharedId = (await ReadAsync(shared)).GetProperty("id").GetGuid();
        var seen = (await GetAsync(reem, $"/api/v1/views?projectId={project}")).Body.EnumerateArray().Single(v => v.GetProperty("id").GetGuid() == sharedId);
        Assert.False(seen.GetProperty("canEdit").GetBoolean());
        Assert.False(seen.GetProperty("isMine").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(reem, HttpMethod.Delete, $"/api/v1/views/{sharedId}", null, shared.Headers.ETag)).StatusCode);
    }

    [Fact]
    public async Task Scenario_6_R10_favorites_are_idempotent_filtered_and_need_a_visible_project()
    {
        using var admin = await factory.AdminClientAsync();
        using var fahad = await factory.SignedInClientAsync("fahad", ApiFactory.DemoPassword);
        using var noura = await factory.SignedInClientAsync("noura", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);

        Assert.Equal(HttpStatusCode.NoContent, (await fahad.PutAsync(new Uri($"/api/v1/projects/{project}/favorite", UriKind.Relative), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await fahad.PutAsync(new Uri($"/api/v1/projects/{project}/favorite", UriKind.Relative), null)).StatusCode);
        var favorites = (await GetAsync(fahad, "/api/v1/projects?favorite=true&pageSize=200")).Body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal([project], favorites.Select(p => p.GetProperty("id").GetGuid()));
        Assert.True(favorites[0].GetProperty("isFavorite").GetBoolean());
        Assert.True((await GetProjectAsync(fahad, project)).Body.GetProperty("isFavorite").GetBoolean());
        Assert.False((await GetProjectAsync(admin, project)).Body.GetProperty("isFavorite").GetBoolean());

        Assert.Equal(HttpStatusCode.NotFound, (await noura.PutAsync(new Uri($"/api/v1/projects/{project}/favorite", UriKind.Relative), null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await fahad.DeleteAsync(new Uri($"/api/v1/projects/{project}/favorite", UriKind.Relative))).StatusCode);
        Assert.Empty((await GetAsync(fahad, "/api/v1/projects?favorite=true")).Body.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Scenario_7_R11_a_user_field_that_gives_a_role_makes_members()
    {
        using var admin = await factory.AdminClientAsync();
        var teamMember = await RoleIdAsync(admin, "team_member");
        var viewer = await RoleIdAsync(admin, "viewer");
        var key = $"sponsor_{Guid.NewGuid():N}"[..20];

        var field = await admin.PostAsJsonAsync(
            new Uri("/api/v1/project-fields", UriKind.Relative), new { key, label = "الراعي", type = "user", multiple = true, grantsRoleId = teamMember });
        Assert.Equal(HttpStatusCode.Created, field.StatusCode);
        Assert.Equal(teamMember, (await ReadAsync(field)).GetProperty("grantsRoleId").GetGuid());

        var text = await admin.PostAsJsonAsync(
            new Uri("/api/v1/project-fields", UriKind.Relative), new { key = key + "_t", label = "نص", type = "text", grantsRoleId = teamMember });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, text.StatusCode);
        Assert.Equal("ProjectField.Invalid", await CodeOfAsync(text));

        var (project, _) = await NewProjectAsync(admin);
        var noura = await UserIdAsync(admin, "noura");
        var abdullah = await UserIdAsync(admin, "abdullah");
        var (_, etag) = await GetProjectAsync(admin, project);
        var saved = await SendAsync(admin, HttpMethod.Put, $"/api/v1/projects/{project}/fields", new { fields = new Dictionary<string, object> { [key] = new[] { noura, abdullah } } }, etag);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var members = (await ReadAsync(saved)).GetProperty("members").EnumerateArray().ToList();
        Assert.Equal(teamMember, members.Single(m => m.GetProperty("userId").GetGuid() == noura).GetProperty("roleId").GetGuid());
        var viewerMember = members.Single(m => m.GetProperty("userId").GetGuid() == abdullah);
        Assert.Equal(viewer, viewerMember.GetProperty("roleId").GetGuid());
        Assert.Contains(teamMember, viewerMember.GetProperty("extraRoleIds").EnumerateArray().Select(r => r.GetGuid()));
    }

    [Fact]
    public async Task Scenario_8_R12_the_accountable_is_told_once()
    {
        using var admin = await factory.AdminClientAsync();
        using var reem = await factory.SignedInClientAsync("reem", ApiFactory.DemoPassword);
        using var fahad = await factory.SignedInClientAsync("fahad", ApiFactory.DemoPassword);
        var (project, _) = await NewProjectAsync(admin);
        var reemId = await UserIdAsync(admin, "reem");
        var (item, _, body) = await CreateAsync(admin, project, assignees: [reemId]);
        var reference = body.GetProperty("ref").GetString()!;

        var (_, etag) = await GetItemAsync(admin, item);
        var planning = new { accountableId = reemId, versionId = (Guid?)null, estimateHours = (decimal?)null, remainingHours = (decimal?)null, progressPercent = (int?)null };
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, HttpMethod.Put, $"/api/v1/work-items/{item}/planning", planning, etag)).StatusCode);
        Assert.Single(await NotificationsAsync(reem, "work-item.accountable", reference));

        // Accountable and assignee at once: one notification for the move. Someone only accountable gets it too.
        var (other, _, otherBody) = await CreateAsync(admin, project, assignees: [reemId]);
        var (_, otherEtag) = await GetItemAsync(admin, other);
        var fahadPlanning = new { accountableId = await UserIdAsync(admin, "fahad"), versionId = (Guid?)null, estimateHours = (decimal?)null, remainingHours = (decimal?)null, progressPercent = (int?)null };
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, HttpMethod.Put, $"/api/v1/work-items/{other}/planning", fahadPlanning, otherEtag)).StatusCode);

        await MoveAsync(admin, item, "in_progress");
        await MoveAsync(admin, other, "in_progress");
        Assert.Single(await NotificationsAsync(reem, "work-item.status-changed", reference + ":"));
        Assert.Single(await NotificationsAsync(fahad, "work-item.status-changed", otherBody.GetProperty("ref").GetString()! + ":"));
    }

    [Fact]
    public async Task Scenario_9_R13_working_days_are_checked_and_give_the_duration()
    {
        using var admin = await factory.AdminClientAsync();
        var (settings, settingsEtag) = await GetAsync(admin, "/api/v1/settings");
        Assert.Equal([1, 2, 3, 4, 7], settings.GetProperty("workingDays").EnumerateArray().Select(d => d.GetInt32()));
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(admin, HttpMethod.Patch, "/api/v1/settings", new { workingDays = Array.Empty<int>() }, settingsEtag)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(admin, HttpMethod.Patch, "/api/v1/settings", new { workingDays = new[] { 1, 1 } }, settingsEtag)).StatusCode);

        var (project, _) = await NewProjectAsync(admin);
        var created = await admin.PostAsJsonAsync(new Uri("/api/v1/work-items", UriKind.Relative), new
        {
            projectId = project, typeId = await TypeIdAsync(admin, "task"), title = "من الأحد للخميس", priority = "high",
            startDate = "2026-03-01", dueDate = "2026-03-05", assigneeIds = Array.Empty<Guid>(),
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = await ReadAsync(created);
        Assert.Equal(5, item.GetProperty("durationDays").GetInt32());
        Assert.Equal(5, (await GetItemAsync(admin, item.GetProperty("id").GetGuid())).Body.GetProperty("durationDays").GetInt32());
        var listed = (await GetAsync(admin, $"/api/v1/work-items?projectId={project}")).Body.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("id").GetGuid() == item.GetProperty("id").GetGuid());
        Assert.Equal(5, listed.GetProperty("durationDays").GetInt32());
        var (undated, _, _) = await CreateAsync(admin, project);
        Assert.Equal(JsonValueKind.Null, (await GetItemAsync(admin, undated)).Body.GetProperty("durationDays").ValueKind);
    }

    [Fact]
    public async Task Scenario_10_the_new_writes_need_a_current_if_match()
    {
        using var admin = await factory.AdminClientAsync();
        var (project, _) = await NewProjectAsync(admin);
        var created = await NewMeetingAsync(admin, project, "توافق");
        var id = (await ReadAsync(created)).GetProperty("id").GetGuid();
        var body = new { title = "جديد", startsAt = StartsAt, durationMinutes = 30 };

        Assert.Equal(HttpStatusCode.PreconditionRequired, (await SendAsync(admin, HttpMethod.Put, $"/api/v1/meetings/{id}", body, null)).StatusCode);
        var changed = await SendAsync(admin, HttpMethod.Put, $"/api/v1/meetings/{id}", body, created.Headers.ETag);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await SendAsync(admin, HttpMethod.Put, $"/api/v1/meetings/{id}", body, created.Headers.ETag)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await SendAsync(admin, HttpMethod.Post, $"/api/v1/meetings/{id}/close", null, created.Headers.ETag)).StatusCode);

        var document = await admin.PostAsJsonAsync(new Uri($"/api/v1/projects/{project}/documents", UriKind.Relative), new { title = "مستند" });
        var documentId = (await ReadAsync(document)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await SendAsync(admin, HttpMethod.Delete, $"/api/v1/documents/{documentId}", null, null)).StatusCode);
        var edited = await SendAsync(admin, HttpMethod.Put, $"/api/v1/documents/{documentId}", new { title = "معدّل" }, document.Headers.ETag);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await SendAsync(admin, HttpMethod.Delete, $"/api/v1/documents/{documentId}", null, document.Headers.ETag)).StatusCode);

        var view = await admin.PostAsJsonAsync(new Uri("/api/v1/views", UriKind.Relative), new { name = "عرض", isPublic = false, state = new { } });
        var viewId = (await ReadAsync(view)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await SendAsync(admin, HttpMethod.Put, $"/api/v1/views/{viewId}", new { name = "x", state = new { } }, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(admin, HttpMethod.Delete, $"/api/v1/views/{viewId}", null, view.Headers.ETag)).StatusCode);
    }
}
