using System.Globalization;
using System.Text.Json;

namespace Ipm.OpenProjectImport;

/// <summary>
/// Spec 16, the third import: adds meetings, documents, saved views, favourites, the roles that user fields grant, the old notifications and the
/// deletions OpenProject recorded, and corrects the types enabled per project (phase 1 read an outdated table). Like phase 2 nothing is wiped:
/// rows get fixed ids and are inserted only when missing, and a row is corrected only while it still holds what phase 1 wrote.
/// </summary>
internal sealed class Phase3Importer(Source op, Source3 op3, Writer w)
{
    private Dictionary<Guid, (string Ref, string Title, Guid ProjectId)> items = [];
    private HashSet<Guid> users = [];
    private HashSet<Guid> projects = [];

    public List<string> Notes { get; } = [];

    public async Task RunAsync(CancellationToken ct)
    {
        items = (await w.QueryAsync("select id, ref, title, project_id from work.work_items", r => (r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetGuid(3)), ct))
            .ToDictionary(x => x.Item1, x => (x.Item2, x.Item3, x.Item4));
        users = [.. await w.QueryAsync("select id from identity.users", r => r.GetGuid(0), ct)];
        projects = [.. await w.QueryAsync("select id from projects.projects", r => r.GetGuid(0), ct)];

        await RolesAsync(ct);
        await ProjectTypesAsync(ct);
        await FieldRolesAsync(ct);
        await FavoritesAsync(ct);
        await MeetingsAsync(ct);
        await DocumentsAsync(ct);
        await SavedViewsAsync(ct);
        await NotificationsAsync(ct);
        await DeletionsAsync(ct);
    }

    private bool IsUser(long id) => op.Users.Exists(u => u.Id == id && u.Type == "User");

    private Guid? UserOf(long? id) => id is { } v && IsUser(v) ? Ids.Of("user", v) : null;

    private Guid StampUser(long? id) => UserOf(id) ?? Ids.Of("user/deleted");

    private string NameOf(long? id) => id is { } v && op.Users.Find(u => u.Id == v) is { } u ? $"{u.First.Trim()} {u.Last.Trim()}".Trim() : "OpenProject";

    // ───────────── the new keys for the roles imported from OpenProject ─────────────

    /// <summary>OpenProject meeting, document and public query permissions → the spec 16 keys.</summary>
    internal static string[] PhaseThreeKeys(IReadOnlySet<string> p)
    {
        var keys = new List<string>();
        if (p.Contains("view_meetings")) { keys.Add("meetings.view"); }
        if (p.Contains("create_meetings") || p.Contains("edit_meetings") || p.Contains("manage_agendas")) { keys.Add("meetings.manage"); }
        if (p.Contains("view_documents")) { keys.Add("documents.view"); }
        if (p.Contains("manage_documents")) { keys.Add("documents.manage"); }
        if (p.Contains("manage_public_queries")) { keys.Add("views.publish"); }
        return [.. keys];
    }

    private async Task RolesAsync(CancellationToken ct)
    {
        foreach (var role in op.Roles.Where(r => r.Type is "ProjectRole" or "WorkPackageRole" && r.Builtin == 0))
        {
            var keys = PhaseThreeKeys(role.Permissions);
            if (keys.Length > 0)
            {
                await w.ExecuteAsync("identity.roles (meetings, documents, views)",
                    "update identity.roles set permissions = array(select distinct unnest(permissions || @p1)) where id = @p0 and not (permissions @> @p1)",
                    [Ids.Of("role", role.Id), keys], ct);
            }
        }
    }

    // ───────────── 16.8 the types enabled per project ─────────────

    private async Task ProjectTypesAsync(CancellationToken ct)
    {
        var typeIds = (await w.QueryAsync("select name, id from config.work_item_types", r => (r.GetString(0), r.GetGuid(1)), ct))
            .GroupBy(x => x.Item1).ToDictionary(g => g.Key, g => g.First().Item2);
        Guid? TypeOf(long opType) => op.Types.Find(t => t.Id == opType) is { } t && typeIds.TryGetValue(t.Name, out var id) ? id : null;
        var allOpTypes = op.Types.Select(t => TypeOf(t.Id)).OfType<Guid>().ToHashSet();

        var current = (await w.QueryAsync("select id, allowed_type_ids, default_type_id from projects.projects", r => (r.GetGuid(0), r.GetFieldValue<Guid[]>(1), r.GetGuid(2)), ct))
            .ToDictionary(x => x.Item1, x => (Allowed: x.Item2.ToHashSet(), Default: x.Item3));

        foreach (var p in op.Projects)
        {
            var id = Ids.Of("project", p.Id);
            if (!current.TryGetValue(id, out var now))
            {
                continue;
            }

            var used = op.WorkPackages.Where(wp => wp.ProjectId == p.Id).Select(wp => wp.TypeId).ToList();

            // What phase 1 wrote: the old table and the types in use, or every type when both were empty.
            var phase1 = op.ProjectTypes.Where(pt => pt.ProjectId == p.Id).Select(pt => pt.TypeId).Concat(used).Distinct().Select(TypeOf).OfType<Guid>().ToHashSet();
            if (phase1.Count == 0)
            {
                phase1 = allOpTypes;
            }

            var correct = op3.ProjectTypes.Where(pt => pt.ProjectId == p.Id).Select(pt => pt.TypeId).Concat(used).Distinct().Select(TypeOf).OfType<Guid>().ToHashSet();
            if (correct.Count == 0 || correct.SetEquals(now.Allowed))
            {
                continue;
            }

            if (!now.Allowed.SetEquals(phase1))
            {
                Notes.Add($"project {p.Identifier}: its work item types were changed in IPM since the move; left as they are");
                continue;
            }

            var ordered = op.Types.Select(t => TypeOf(t.Id)).OfType<Guid>().Where(correct.Contains).ToArray();
            var defaultType = correct.Contains(now.Default) ? now.Default : ordered[0];
            await w.ExecuteAsync("projects.projects (work item types)", "update projects.projects set allowed_type_ids = @p1, default_type_id = @p2 where id = @p0",
                [id, ordered, defaultType], ct);
        }
    }

    // ───────────── 16.5 user fields that grant a role ─────────────

    private async Task FieldRolesAsync(CancellationToken ct)
    {
        foreach (var (fieldId, roleId) in op3.FieldRoles)
        {
            await w.ExecuteAsync("config.project_fields (grants role)",
                "update config.project_fields set grants_role_id = @p1 where id = @p0 and grants_role_id is null and type = 'user' and exists (select 1 from identity.roles where id = @p1)",
                [Ids.Of("project-field", fieldId), Ids.Of("role", roleId)], ct);
        }
    }

    // ───────────── 16.4 favourites ─────────────

    private async Task FavoritesAsync(CancellationToken ct)
    {
        foreach (var (userId, projectId, at) in op3.Favorites)
        {
            if (UserOf(userId) is not { } user || !projects.Contains(Ids.Of("project", projectId)))
            {
                Notes.Add($"favourite of user {userId} on project {projectId} not imported");
                continue;
            }

            await w.InsertAsync("projects.project_favorites", [("user_id", user), ("project_id", Ids.Of("project", projectId)), ("created_at", at)], ifMissing: true, ct);
        }
    }

    // ───────────── 16.1 meetings ─────────────

    private async Task MeetingsAsync(CancellationToken ct)
    {
        foreach (var m in op3.Meetings)
        {
            var project = Ids.Of("project", m.ProjectId);
            if (!projects.Contains(project))
            {
                Notes.Add($"meeting {m.Id} «{m.Title}»: its project is not in IPM; not imported");
                continue;
            }

            var id = Ids.Of("meeting", m.Id);
            var watchers = op3.MeetingWatchers.Where(x => x.MeetingId == m.Id).Select(x => UserOf(x.UserId)).OfType<Guid>().Distinct().ToArray();

            // OpenProject: open 0, in progress 1, closed 5. IPM has open and closed.
            var added = await w.InsertAsync("work.meetings",
            [
                ("id", id), ("project_id", project), ("title", Text.Clip(m.Title.Trim(), 200)), ("location", Text.Clip(m.Location.Trim(), 200)),
                ("starts_at", m.StartsAt), ("duration_minutes", Math.Clamp((int)Math.Round(m.DurationHours * 60), 1, 1440)),
                ("state", m.State == 5 ? "closed" : "open"), ("author_id", StampUser(m.AuthorId)), ("watcher_ids", watchers), ("revision", 0),
                ("created_at", m.CreatedAt), ("created_by", StampUser(m.AuthorId)), ("updated_at", m.UpdatedAt), ("updated_by", null),
            ], ifMissing: true, ct);
            if (added == 0)
            {
                continue;
            }

            foreach (var p in op3.Participants.Where(x => x.MeetingId == m.Id))
            {
                if (UserOf(p.UserId) is not { } user)
                {
                    continue;
                }

                await w.InsertAsync("work.meeting_participants",
                    [("id", Ids.Of($"meeting-participant/{m.Id}/{p.UserId}")), ("meeting_id", id), ("user_id", user), ("invited", p.Invited), ("attended", p.Attended)],
                    ifMissing: true, ct);
            }

            var position = 0;
            foreach (var a in op3.Agenda.Where(x => x.MeetingId == m.Id).OrderBy(x => x.InBacklog).ThenBy(x => x.Position))
            {
                var item = a.WorkPackageId is { } wp && items.ContainsKey(Ids.Of("work-item", wp)) ? Ids.Of("work-item", wp) : (Guid?)null;
                var title = Text.Clip(a.Title.Trim(), 300);
                if (title.Length == 0 && item is null)
                {
                    title = "بند";
                }

                await w.InsertAsync("work.meeting_agenda_items",
                [
                    ("id", Ids.Of("agenda-item", a.Id)), ("meeting_id", id), ("title", title), ("notes", Text.Clip(Text.Plain(a.Notes).Trim(), 50_000)),
                    ("duration_minutes", a.DurationMinutes is > 0 and <= 1440 ? a.DurationMinutes : null), ("presenter_id", UserOf(a.PresenterId)),
                    ("work_item_id", item), ("position", ++position), ("in_backlog", a.InBacklog), ("outcome", string.Empty),
                ], ifMissing: true, ct);
            }
        }
    }

    // ───────────── 16.2 documents ─────────────

    private async Task DocumentsAsync(CancellationToken ct)
    {
        var types = (await w.QueryAsync("select normalized_name, id from config.document_types", r => (r.GetString(0), r.GetGuid(1)), ct))
            .ToDictionary(x => x.Item1, x => x.Item2);
        var order = types.Count;
        foreach (var (name, _, _) in op3.DocumentTypes)
        {
            if (types.ContainsKey(name.ToUpperInvariant()))
            {
                continue;
            }

            var id = Ids.Of($"document-type/{name}");
            await w.InsertAsync("config.document_types",
            [
                ("id", id), ("name", name), ("normalized_name", name.ToUpperInvariant()), ("sort_order", ++order), ("is_active", true), ("is_default", false),
                ("created_at", DateTimeOffset.UtcNow), ("created_by", null), ("updated_at", null), ("updated_by", null),
            ], ifMissing: true, ct);
            types[name.ToUpperInvariant()] = id;
        }

        foreach (var d in op3.Documents)
        {
            var project = Ids.Of("project", d.ProjectId);
            if (!projects.Contains(project))
            {
                Notes.Add($"document {d.Id} «{d.Title}»: its project is not in IPM; not imported");
                continue;
            }

            var type = d.TypeName is { } t && types.TryGetValue(t.ToUpperInvariant(), out var tid) ? tid : (Guid?)null;
            await w.InsertAsync("projects.documents",
            [
                ("id", Ids.Of("document", d.Id)), ("project_id", project), ("type_id", type), ("title", Text.Clip(d.Title.Trim(), 200)),
                ("body", Text.Clip(Text.Plain(d.Description).Trim(), 50_000)), ("author_id", StampUser(d.AuthorId)), ("deleted_at", null), ("deleted_by", null),
                ("created_at", d.CreatedAt), ("created_by", StampUser(d.AuthorId)), ("updated_at", d.UpdatedAt), ("updated_by", null),
            ], ifMissing: true, ct);
        }
    }

    // ───────────── 16.3 saved views ─────────────

    private async Task SavedViewsAsync(CancellationToken ct)
    {
        var statusIds = (await w.QueryAsync("select name, id from config.statuses where scope = 'work-item'", r => (r.GetString(0), r.GetGuid(1)), ct))
            .GroupBy(x => x.Item1).ToDictionary(g => g.Key, g => g.First().Item2);
        string[] StatusesWhere(bool closed) => [.. op.Statuses.Where(s => s.IsClosed == closed && statusIds.ContainsKey(s.Name)).Select(s => statusIds[s.Name].ToString())];

        foreach (var q in op3.Queries)
        {
            if (UserOf(q.UserId) is not { } owner)
            {
                Notes.Add($"saved query {q.Id} «{q.Name}»: its owner is not in IPM; not imported");
                continue;
            }

            // OpenProject keeps filters as YAML. The two saved queries only filter on open/closed status; anything else is reported.
            var filters = new Dictionary<string, object>();
            var yaml = q.Filters.Replace("\r", string.Empty, StringComparison.Ordinal);
            if (yaml.Contains("status_id:\n  :operator: o", StringComparison.Ordinal))
            {
                filters["statusId"] = StatusesWhere(closed: false);
            }
            else if (yaml.Contains("status_id:\n  :operator: c", StringComparison.Ordinal))
            {
                filters["statusId"] = StatusesWhere(closed: true);
            }

            var other = yaml.Split('\n').Where(l => l.Length > 0 && !l.StartsWith(' ') && !l.StartsWith('-') && l.EndsWith(':')).Select(l => l.TrimEnd(':'))
                .Where(f => f != "status_id").ToList();
            if (other.Count > 0)
            {
                Notes.Add($"saved query «{q.Name}»: filters {string.Join(", ", other)} have no IPM equivalent; kept the rest");
            }

            var project = q.ProjectId is { } pid ? Ids.Of("project", pid) : (Guid?)null;
            if (project is { } pr)
            {
                filters["projectId"] = pr.ToString();
            }

            // Manual sorting has no IPM equivalent: the view falls back to the list's default order.
            object? sort = q.Sort.Contains("- id", StringComparison.Ordinal) ? new { field = "ref", direction = q.Sort.Contains("desc", StringComparison.Ordinal) ? "desc" : "asc" } : null;
            var state = sort is null ? (object)new { filters, view = "table" } : new { filters, view = "table", sort };

            await w.InsertAsync("work.saved_views",
            [
                ("id", Ids.Of("saved-view", q.Id)), ("owner_id", owner), ("project_id", project), ("name", Text.Clip(q.Name.Trim(), 120)), ("is_public", q.Public),
                ("state", Jsonb.Of(state)), ("created_at", q.CreatedAt), ("created_by", owner), ("updated_at", null), ("updated_by", null),
            ], ifMissing: true, ct);
        }
    }

    // ───────────── 16.6 old notifications ─────────────

    private async Task NotificationsAsync(CancellationToken ct)
    {
        foreach (var n in op3.Notifications)
        {
            var item = Ids.Of("work-item", n.WorkPackageId);
            if (UserOf(n.RecipientId) is not { } recipient || !items.TryGetValue(item, out var wi))
            {
                Notes.Add($"notification {n.Id}: recipient or work package not in IPM; not imported");
                continue;
            }

            // OpenProject reasons: mentioned 0, assigned 1, watched 2, responsible 9 (the only ones present).
            var (kind, title) = n.Reason switch
            {
                0 => ("comment.mentioned", $"ذكرك {NameOf(n.ActorId)} في تعليق"),
                1 => ("work-item.assigned", "تحديث على عمل مكلّف فيه"),
                9 => ("work-item.accountable", "تحديث على عمل أنت مسؤول عنه"),
                2 => ("work-item.watched", "تحديث على عمل تتابعه"),
                _ => ("work-item.watched", "تحديث على عمل"),
            };
            var notes = Text.Plain(n.Notes).Trim().ReplaceLineEndings(" ");
            var body = notes.Length > 0 ? $"{wi.Ref} {wi.Title} — {NameOf(n.ActorId)}: {notes}" : $"{wi.Ref} {wi.Title} — {NameOf(n.ActorId)}";

            await w.InsertAsync("activity.notifications",
            [
                ("id", Ids.Of("notification", n.Id)), ("user_id", recipient), ("kind", kind), ("title", Text.Clip(title, 200)), ("body", Text.Clip(body, 500)),
                ("link", $"/work-items/{item}"), ("project_id", wi.ProjectId), ("subject_type", "work-item"), ("subject_id", item), ("actor_id", UserOf(n.ActorId)),
                ("read_at", n.Read ? n.UpdatedAt : null), ("created_at", n.CreatedAt),
            ], ifMissing: true, ct);
        }
    }

    // ───────────── 16.9 what OpenProject deleted ─────────────

    private async Task DeletionsAsync(CancellationToken ct)
    {
        foreach (var d in op3.Deletions)
        {
            string? Str(string name) => d.Object.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            long? Number(string name) => d.Object.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : null;

            var (projectOp, field, label) = d.ItemType == "WorkPackage"
                ? (Number("project_id"), "work_item_deleted", $"#{d.ItemId} {Str("subject")}")
                : (Number("parent_id"), "subproject_deleted", Str("name") ?? $"#{d.ItemId}");
            var project = projectOp is { } p ? Ids.Of("project", p) : Guid.Empty;
            if (!projects.Contains(project))
            {
                Notes.Add($"{d.ItemType} {d.ItemId} «{label}» deleted in OpenProject on {Day(d.At)}: no IPM project to record it on");
                continue;
            }

            await w.InsertAsync("projects.project_history",
            [
                ("id", Ids.Of($"deletion/{d.ItemType}/{d.ItemId}")), ("project_id", project), ("journal_version", 0), ("at", d.At), ("actor_id", StampUser(d.UserId)),
                ("changes", Jsonb.Of(new[] { new { field, from = label, to = (string?)null } })), ("source", "openproject"),
            ], ifMissing: true, ct);
        }
    }

    private static string Day(DateTimeOffset at) => at.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
