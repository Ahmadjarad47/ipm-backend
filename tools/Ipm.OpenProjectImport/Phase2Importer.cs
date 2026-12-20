using System.Globalization;
using System.Text.Json.Nodes;
using Ipm.Domain.Identity;

namespace Ipm.OpenProjectImport;

/// <summary>
/// Spec 15, the second import: adds what phase 2 of IPM can now hold (time, reactions, OpenProject history, departments as members, extra
/// roles, workflow role rules) on top of the data imported in phase 1. Nothing is wiped and nothing a user made in IPM is touched: rows get the
/// same fixed ids as in phase 1 and are inserted only when missing; the updates only fill in what phase 1 could not hold.
/// </summary>
internal sealed class Phase2Importer(Source op, Source2 op2, Writer w)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private HashSet<Guid> items = [];
    private HashSet<Guid> comments = [];
    private Dictionary<Guid, Guid> departmentOfUser = [];

    public List<string> Notes { get; } = [];

    public async Task RunAsync(CancellationToken ct)
    {
        items = [.. await w.QueryAsync("select id from work.work_items", r => r.GetGuid(0), ct)];
        comments = [.. await w.QueryAsync("select id from work.comments", r => r.GetGuid(0), ct)];
        departmentOfUser = (await w.QueryAsync("select id, department_id from identity.users", r => (r.GetGuid(0), r.GetGuid(1)), ct)).ToDictionary(x => x.Item1, x => x.Item2);

        await RolesAsync(ct);
        await WorkflowRulesAsync(ct);
        await DepartmentsAndRolesOfMembersAsync(ct);
        await TimeAsync(ct);
        await ReactionsAsync(ct);
        await WorkItemHistoryAsync(ct);
        await ProjectHistoryAsync(ct);
    }

    private Guid UserOf(long id) => op.Users.Exists(u => u.Id == id && u.Type == "User") ? Ids.Of("user", id) : Ids.Of("user/deleted");

    private string NameOf(long? id) => id is { } v && op.Users.Find(u => u.Id == v) is { } u
        ? $"{u.First.Trim()} {u.Last.Trim()}".Trim()
        : id is { } g && op.Groups.TryGetValue(g, out var group) ? group : id is null ? string.Empty : $"#{id}";

    // ───────────── roles: the time keys, and the roles only workflows name ─────────────

    /// <summary>OpenProject time permissions → IPM time keys (spec 15 §3).</summary>
    private static string[] TimeKeys(IReadOnlySet<string> p)
    {
        var keys = new List<string>();
        if (p.Contains("log_own_time") || p.Contains("log_time")) { keys.Add(Permissions.TimeLog); }
        if (p.Contains("view_time_entries")) { keys.Add(Permissions.TimeView); }
        if (p.Contains("edit_time_entries") || p.Contains("log_time")) { keys.Add(Permissions.TimeManage); }
        return [.. keys];
    }

    private async Task RolesAsync(CancellationToken ct)
    {
        var existing = (await w.QueryAsync("select id from identity.roles", r => r.GetGuid(0), ct)).ToHashSet();
        var neededForWorkflows = op2.WorkflowRules.Select(r => r.RoleId).ToHashSet();
        foreach (var role in op.Roles.Where(r => r.Type is "ProjectRole" or "WorkPackageRole" && r.Builtin == 0))
        {
            var id = Ids.Of("role", role.Id);
            var time = TimeKeys(role.Permissions);
            if (existing.Contains(id))
            {
                if (time.Length > 0)
                {
                    await w.ExecuteAsync("identity.roles (time keys)",
                        "update identity.roles set permissions = array(select distinct unnest(permissions || @p1)) where id = @p0 and not (permissions @> @p1)",
                        [id, time], ct);
                }

                continue;
            }

            // A role nobody holds but a workflow names (OpenProject's "Work package editor"): it keeps those transitions restricted.
            if (!neededForWorkflows.Contains(role.Id))
            {
                continue;
            }

            var granted = Importer.Translate(role.Permissions, global: false).Concat(time).Distinct().ToArray();
            var key = "op_" + Text.Key(role.Name, $"role_{role.Id}");
            await w.InsertAsync("identity.roles",
            [
                ("id", id), ("key", key.Length > 40 ? key[..40] : key), ("name", role.Name),
                ("description", $"دور من OpenProject «{role.Name}» تستعمله قواعد سير العمل."), ("scope", "project"), ("is_built_in", false),
                ("permissions", granted), ("denied", Array.Empty<string>()), ("created_at", Now), ("created_by", null), ("updated_at", null), ("updated_by", null),
            ], ifMissing: true, ct);
        }
    }

    // ───────────── workflows: who may take each transition ─────────────

    private async Task WorkflowRulesAsync(CancellationToken ct)
    {
        var typeWorkflow = (await w.QueryAsync("select name, workflow_id from config.work_item_types where workflow_id is not null", r => (r.GetString(0), r.GetGuid(1)), ct))
            .GroupBy(x => x.Item1).ToDictionary(g => g.Key, g => g.First().Item2);
        var statusIds = (await w.QueryAsync("select name, id from config.statuses where scope = 'work-item' and is_active", r => (r.GetString(0), r.GetGuid(1)), ct))
            .GroupBy(x => x.Item1).ToDictionary(g => g.Key, g => g.First().Item2);
        var workflows = (await w.QueryAsync("select id, transitions::text from config.workflows", r => (r.GetGuid(0), r.GetString(1)), ct)).ToDictionary(x => x.Item1, x => x.Item2);

        foreach (var type in op.Types)
        {
            if (!typeWorkflow.TryGetValue(type.Name, out var workflowId) || !workflows.TryGetValue(workflowId, out var json))
            {
                Notes.Add($"type «{type.Name}»: no IPM workflow found, rules not set");
                continue;
            }

            var transitions = JsonNode.Parse(json)!.AsArray();
            var changed = 0;
            foreach (var transition in transitions.OfType<JsonObject>())
            {
                var from = transition["fromStatusId"]!.GetValue<Guid>();
                var to = transition["toStatusId"]!.GetValue<Guid>();
                var rules = op2.WorkflowRules
                    .Where(r => r.TypeId == type.Id && statusIds.TryGetValue(OpStatusName(r.OldStatusId), out var f) && f == from
                        && statusIds.TryGetValue(OpStatusName(r.NewStatusId), out var t) && t == to)
                    .Select(r => (RoleId: Ids.Of("role", r.RoleId), When: r.Author ? "author" : r.Assignee ? "assignee" : "always"))
                    .Distinct()
                    .ToList();
                // Rules someone already set in IPM stay as they are.
                if (rules.Count == 0 || transition["rules"] is JsonArray { Count: > 0 })
                {
                    continue;
                }

                var array = new JsonArray();
                foreach (var (roleId, when) in rules)
                {
                    array.Add(new JsonObject { ["roleId"] = roleId, ["when"] = when });
                }

                transition["rules"] = array;
                changed++;
            }

            if (changed > 0)
            {
                await w.ExecuteAsync("config.workflows (role rules)", "update config.workflows set transitions = @p1 where id = @p0",
                    [workflowId, new Jsonb(transitions.ToJsonString())], ct);
            }
        }
    }

    private string OpStatusName(long id) => op.Statuses.Find(s => s.Id == id)?.Name ?? string.Empty;

    // ───────────── members: departments, the memberships they bring, extra roles ─────────────

    private async Task DepartmentsAndRolesOfMembersAsync(CancellationToken ct)
    {
        var touchedProjects = new HashSet<Guid>();
        foreach (var link in op2.MemberRoles.Where(m => m.UserType == "Group").GroupBy(m => (m.ProjectId, m.UserId)))
        {
            var projectId = Ids.Of("project", link.Key.ProjectId);
            var departmentId = Ids.Of("group", link.Key.UserId);
            var roleId = Ids.Of("role", link.First().RoleId);
            var added = await w.InsertAsync("projects.project_departments",
            [
                ("id", Ids.Of($"project-department/{link.Key.ProjectId}/{link.Key.UserId}")), ("project_id", projectId), ("department_id", departmentId),
                ("role_id", roleId), ("created_at", Now), ("created_by", null), ("updated_at", null), ("updated_by", null),
            ], ifMissing: true, ct);
            if (added > 0)
            {
                touchedProjects.Add(projectId);
            }
        }

        var linked = (await w.QueryAsync("select project_id, department_id from projects.project_departments", r => (r.GetGuid(0), r.GetGuid(1)), ct)).ToHashSet();
        foreach (var member in op2.MemberRoles.Where(m => m.UserType == "User").GroupBy(m => (m.ProjectId, m.UserId)))
        {
            var projectId = Ids.Of("project", member.Key.ProjectId);
            var userId = Ids.Of("user", member.Key.UserId);

            // A membership OpenProject had only through a group came from the department.
            if (member.All(m => m.Inherited) && departmentOfUser.TryGetValue(userId, out var department) && linked.Contains((projectId, department)))
            {
                if (await w.ExecuteAsync("projects.project_members (via department)",
                    "update projects.project_members set via_department_id = @p2 where project_id = @p0 and user_id = @p1 and via_department_id is null",
                    [projectId, userId, department], ct) > 0)
                {
                    touchedProjects.Add(projectId);
                }
            }

            // Spec 15 R11: the other direct roles become extra roles next to the main one phase 1 kept.
            var direct = member.Where(m => !m.Inherited).Select(m => Ids.Of("role", m.RoleId)).Distinct().ToList();
            if (direct.Count > 1)
            {
                if (await w.ExecuteAsync("projects.project_members (extra roles)",
                    "update projects.project_members set extra_role_ids = array(select unnest(@p2) except select role_id) where project_id = @p0 and user_id = @p1 and cardinality(extra_role_ids) = 0",
                    [projectId, userId, direct.ToArray()], ct) > 0)
                {
                    touchedProjects.Add(projectId);
                }
            }
        }

        foreach (var projectId in touchedProjects)
        {
            await w.ExecuteAsync("projects.projects (members revision)", "update projects.projects set members_revision = members_revision + 1 where id = @p0", [projectId], ct);
        }
    }

    // ───────────── time ─────────────

    private async Task TimeAsync(CancellationToken ct)
    {
        var activities = (await w.QueryAsync("select normalized_name, id from config.time_activities", r => (r.GetString(0), r.GetGuid(1)), ct)).ToDictionary(x => x.Item1, x => x.Item2);
        var order = activities.Count;
        foreach (var (opId, name) in op2.Activities)
        {
            if (activities.ContainsKey(name.ToUpperInvariant()))
            {
                continue;
            }

            var id = Ids.Of("time-activity", opId);
            await w.InsertAsync("config.time_activities",
            [
                ("id", id), ("name", name), ("normalized_name", name.ToUpperInvariant()), ("sort_order", ++order), ("is_active", true), ("is_default", false),
                ("created_at", Now), ("created_by", null), ("updated_at", null), ("updated_by", null),
            ], ifMissing: true, ct);
            activities[name.ToUpperInvariant()] = id;
        }

        foreach (var e in op2.TimeEntries)
        {
            var item = e.WorkPackageId is { } wp ? Ids.Of("work-item", wp) : Guid.Empty;
            if (!items.Contains(item))
            {
                Notes.Add($"time entry {e.Id}: its work package is not in IPM; not imported");
                continue;
            }

            var hours = Math.Round((decimal)e.Hours, 2);
            if (hours is <= 0 or > 999)
            {
                Notes.Add($"time entry {e.Id}: {hours} hours is outside 0–999; not imported");
                continue;
            }

            var activity = e.ActivityId is { } a && op2.Activities.TryGetValue(a, out var activityName) ? activities.GetValueOrDefault(activityName.ToUpperInvariant()) : (Guid?)null;
            await w.InsertAsync("work.time_entries",
            [
                ("id", Ids.Of("time-entry", e.Id)), ("project_id", Ids.Of("project", e.ProjectId)), ("work_item_id", item), ("user_id", UserOf(e.UserId)),
                ("logged_by", UserOf(e.LoggedBy)), ("spent_on", e.SpentOn), ("hours", hours), ("activity_id", activity == Guid.Empty ? null : activity),
                ("comment", Text.Clip(Text.Plain(e.Comment).Trim(), 1000)), ("created_at", e.CreatedAt), ("created_by", UserOf(e.LoggedBy)),
                ("updated_at", e.UpdatedAt), ("updated_by", null),
            ], ifMissing: true, ct);
        }
    }

    // ───────────── reactions ─────────────

    private async Task ReactionsAsync(CancellationToken ct)
    {
        var names = new Dictionary<string, string>
        {
            ["grinning_face_with_smiling_eyes"] = "laugh",
            ["party_popper"] = "hooray",
            ["confused_face"] = "confused",
            ["red_heart"] = "heart",
        };
        foreach (var r in op2.Reactions)
        {
            var emoji = names.GetValueOrDefault(r.Reaction, r.Reaction);
            var comment = Ids.Of("comment", r.TargetId);
            if (r.Type != "Journal" || !comments.Contains(comment) || !Ipm.Domain.Work.CommentReaction.IsAllowed(emoji))
            {
                Notes.Add($"reaction {r.Id} ({r.Reaction} on {r.Type} {r.TargetId}) not imported");
                continue;
            }

            await w.InsertAsync("work.comment_reactions",
                [("id", Ids.Of("reaction", r.Id)), ("comment_id", comment), ("user_id", UserOf(r.UserId)), ("emoji", emoji), ("created_at", r.CreatedAt)],
                ifMissing: true, ct);
        }
    }

    // ───────────── OpenProject history ─────────────

    private string Option(long fieldId, string value)
    {
        var field = op.CustomFields.Find(f => f.Id == fieldId);
        if (field?.Format == "list" && long.TryParse(value, CultureInfo.InvariantCulture, out var optionId))
        {
            return op.Options.Find(o => o.Id == optionId)?.Value.Trim() ?? value;
        }

        if (field?.Format == "user" && long.TryParse(value, CultureInfo.InvariantCulture, out var userId))
        {
            return NameOf(userId);
        }

        return value;
    }

    private List<HistoryChangeRow> CustomChanges(long? previousJournal, long journal)
    {
        string Values(long? j, long field) => j is null ? string.Empty
            : string.Join("، ", op2.CustomValues.Where(c => c.JournalId == j && c.FieldId == field && c.Value.Length > 0).Select(c => Option(field, c.Value)));

        var fields = op2.CustomValues.Where(c => c.JournalId == journal || c.JournalId == previousJournal).Select(c => c.FieldId).Distinct();
        var changes = new List<HistoryChangeRow>();
        foreach (var field in fields)
        {
            var before = Values(previousJournal, field);
            var after = Values(journal, field);
            if (before != after)
            {
                changes.Add(new HistoryChangeRow($"cf:{op.CustomFields.Find(f => f.Id == field)?.Name ?? field.ToString(CultureInfo.InvariantCulture)}", Empty(before), Empty(after)));
            }
        }

        return changes;
    }

    private static string? Empty(string? text) => string.IsNullOrEmpty(text) ? null : text;

    private static string? Num(double? value) => value?.ToString("0.##", CultureInfo.InvariantCulture);

    private static string? Day(DateOnly? value) => value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private sealed record HistoryChangeRow(string Field, string? From, string? To);

    private async Task WorkItemHistoryAsync(CancellationToken ct)
    {
        foreach (var group in op2.WorkPackageVersions.GroupBy(v => v.WorkPackageId))
        {
            var item = Ids.Of("work-item", group.Key);
            if (!items.Contains(item))
            {
                continue;
            }

            OpWpSnapshot? previous = null;
            foreach (var v in group.OrderBy(v => v.Version))
            {
                var changes = new List<HistoryChangeRow>();
                void Add(string field, string? before, string? after)
                {
                    if (Empty(before) != Empty(after))
                    {
                        changes.Add(new HistoryChangeRow(field, Empty(before), Empty(after)));
                    }
                }

                Add("subject", previous?.Subject, v.Subject);
                Add("description", previous is null ? null : Text.Plain(previous.Description), Text.Plain(v.Description));
                Add("type", previous is null ? null : op.Types.Find(t => t.Id == previous.TypeId)?.Name, op.Types.Find(t => t.Id == v.TypeId)?.Name);
                Add("status", previous is null ? null : OpStatusName(previous.StatusId), OpStatusName(v.StatusId));
                Add("priority", previous is null ? null : op.Priorities.GetValueOrDefault(previous.PriorityId), op.Priorities.GetValueOrDefault(v.PriorityId));
                Add("assignee", NameOf(previous?.AssignedTo), NameOf(v.AssignedTo));
                Add("accountable", NameOf(previous?.Responsible), NameOf(v.Responsible));
                Add("version", previous?.VersionId is { } pv ? op.Versions.Find(x => x.Id == pv)?.Name : null, v.VersionId is { } cv ? op.Versions.Find(x => x.Id == cv)?.Name : null);
                Add("start_date", Day(previous?.StartDate), Day(v.StartDate));
                Add("due_date", Day(previous?.DueDate), Day(v.DueDate));
                Add("estimated_hours", Num(previous?.EstimatedHours), Num(v.EstimatedHours));
                Add("remaining_hours", Num(previous?.RemainingHours), Num(v.RemainingHours));
                Add("done_ratio", previous?.DoneRatio is { } pd ? $"{pd}%" : null, v.DoneRatio is { } cd ? $"{cd}%" : null);
                Add("parent", previous?.ParentId is { } pp ? $"#{pp}" : null, v.ParentId is { } cp ? $"#{cp}" : null);
                Add("project", previous is null ? null : op.Projects.Find(p => p.Id == previous.ProjectId)?.Name, op.Projects.Find(p => p.Id == v.ProjectId)?.Name);
                changes.AddRange(CustomChanges(previous?.JournalId, v.JournalId));

                var filesBefore = previous is null ? [] : op2.Files.Where(f => f.JournalId == previous.JournalId).Select(f => (f.AttachmentId, f.FileName)).ToHashSet();
                var filesNow = op2.Files.Where(f => f.JournalId == v.JournalId).Select(f => (f.AttachmentId, f.FileName)).ToHashSet();
                changes.AddRange(filesNow.Except(filesBefore).Select(f => new HistoryChangeRow("attachment_added", null, f.FileName)));
                changes.AddRange(filesBefore.Except(filesNow).Select(f => new HistoryChangeRow("attachment_removed", f.FileName, null)));

                if (changes.Count > 0)
                {
                    await w.InsertAsync("work.work_item_history",
                    [
                        ("id", Ids.Of("wp-history", v.JournalId)), ("work_item_id", item), ("journal_version", v.Version), ("at", v.At), ("actor_id", UserOf(v.UserId)),
                        ("changes", Jsonb.Of(changes.Select(c => new { field = c.Field, from = c.From, to = c.To }))), ("source", "openproject"),
                    ], ifMissing: true, ct);
                }

                previous = v;
            }
        }
    }

    private async Task ProjectHistoryAsync(CancellationToken ct)
    {
        string? Code(int? code) => code switch
        {
            0 => "on-track", 1 => "at-risk", 2 => "off-track", 3 => "not-started", 4 => "finished", 5 => "discontinued", _ => null,
        };

        foreach (var group in op2.ProjectVersions.GroupBy(v => v.ProjectId))
        {
            var project = Ids.Of("project", group.Key);
            OpProjectSnapshot? previous = null;
            foreach (var v in group.OrderBy(v => v.Version))
            {
                var changes = new List<HistoryChangeRow>();
                void Add(string field, string? before, string? after)
                {
                    if (Empty(before) != Empty(after))
                    {
                        changes.Add(new HistoryChangeRow(field, Empty(before), Empty(after)));
                    }
                }

                Add("name", previous?.Name, v.Name);
                Add("identifier", previous?.Identifier, v.Identifier);
                Add("description", previous is null ? null : Text.Plain(previous.Description), Text.Plain(v.Description));
                Add("public", previous?.Public.ToString(), v.Public.ToString());
                Add("active", previous?.Active.ToString(), v.Active.ToString());
                Add("parent_project", previous?.ParentId is { } pp ? op.Projects.Find(p => p.Id == pp)?.Name : null, v.ParentId is { } cp ? op.Projects.Find(p => p.Id == cp)?.Name : null);
                Add("status_code", Code(previous?.StatusCode), Code(v.StatusCode));
                Add("status_explanation", previous is null ? null : Text.Plain(previous.StatusExplanation), Text.Plain(v.StatusExplanation));
                changes.AddRange(CustomChanges(previous?.JournalId, v.JournalId));

                if (changes.Count > 0)
                {
                    await w.InsertAsync("projects.project_history",
                    [
                        ("id", Ids.Of("project-history", v.JournalId)), ("project_id", project), ("journal_version", v.Version), ("at", v.At), ("actor_id", UserOf(v.UserId)),
                        ("changes", Jsonb.Of(changes.Select(c => new { field = c.Field, from = c.From, to = c.To }))), ("source", "openproject"),
                    ], ifMissing: true, ct);
                }

                previous = v;
            }
        }
    }
}
