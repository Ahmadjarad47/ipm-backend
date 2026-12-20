using System.Globalization;
using System.Security.Cryptography;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;

namespace Ipm.OpenProjectImport;

/// <summary>A file to put in the IPM store before the rows that point at it are committed.</summary>
internal sealed record PendingFile(string Key, string Path, string ContentType);

/// <summary>
/// Maps every OpenProject row that IPM can hold to IPM rows (docs/modules/14-openproject-parity.md, "the move") and writes them. The caller
/// wipes IPM first, in the same transaction. Rules taken here are listed in the report and in the spec.
/// </summary>
internal sealed class Importer(Source op, string filesRoot)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private readonly Dictionary<long, (Guid Id, string UserName)> users = [];
    private readonly Dictionary<long, Guid> userDepartment = [];
    private readonly Dictionary<long, Guid> projectIds = [];
    private readonly Dictionary<long, string> projectCodes = [];
    private readonly Dictionary<long, Guid> roleIds = [];
    private readonly Dictionary<long, int> roleWeight = [];
    private readonly Dictionary<long, (Guid Id, string Category, int? Progress)> statuses = [];
    private readonly Dictionary<long, (Guid Id, string Key)> types = [];
    private readonly Dictionary<long, Guid> versions = [];
    private readonly Dictionary<long, Guid> items = [];
    private readonly Dictionary<long, string> fileNames = [];
    private Guid admin;
    private Guid deletedUser;

    public List<PendingFile> Files { get; } = [];

    public List<string> Notes { get; } = [];

    /// <summary>The OpenProject project id → IPM code, the visible change everyone will notice.</summary>
    public IReadOnlyDictionary<long, string> ProjectCodes => projectCodes;

    public IReadOnlyDictionary<long, (Guid Id, string UserName)> Users => users;

    public async Task WriteAsync(Writer w, CancellationToken ct)
    {
        foreach (var a in op.Attachments)
        {
            fileNames[a.Id] = CommentAttachment.SanitizeFileName(a.FileName);
        }

        await DepartmentsAsync(w, ct);
        await RolesAsync(w, ct);
        await UsersAsync(w, ct);
        await StatusesAsync(w, ct);
        await WorkflowsAndTypesAsync(w, ct);
        await RelationTypesAsync(w, ct);
        await SettingsAsync(w, ct);
        await ProjectFieldsAsync(w, ct);
        await ProjectsAsync(w, ct);
        await VersionsAsync(w, ct);
        await WorkItemsAsync(w, ct);
        await HistoryAsync(w, ct);
        await WatchersAsync(w, ct);
        await RelationsAsync(w, ct);
        await AttachmentsAsync(w, ct);
        await CommentsAsync(w, ct);
    }

    private static (string, object?)[] Stamps(DateTimeOffset createdAt, Guid? createdBy = null, DateTimeOffset? updatedAt = null) =>
        [("created_at", createdAt), ("created_by", createdBy), ("updated_at", updatedAt), ("updated_by", null)];

    private Guid UserOf(long openProjectUserId) => users.TryGetValue(openProjectUserId, out var u) ? u.Id : deletedUser;

    // ───────────────────────── people ─────────────────────────

    private async Task DepartmentsAsync(Writer w, CancellationToken ct)
    {
        await w.InsertAsync("org.departments",
        [
            ("id", Ids.DefaultDepartment), ("name", "الإدارة العامة"), ("normalized_name", "الإدارة العامة".ToUpperInvariant()),
            ("description", "القسم الافتراضي لمن لم يكن في مجموعة في OpenProject."), ("is_active", true), ("is_default", true), .. Stamps(Now),
        ], ct);

        // OpenProject groups are the teams; each becomes a department (the same name twice gets a number).
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "الإدارة العامة" };
        var departmentOf = new Dictionary<long, Guid>();
        foreach (var (groupId, groupName) in op.Groups.OrderBy(g => g.Key))
        {
            var name = groupName.Length == 0 ? $"مجموعة {groupId}" : groupName;
            for (var i = 2; !names.Add(name); i++)
            {
                name = $"{groupName} ({i})";
            }

            var id = Ids.Of("group", groupId);
            departmentOf[groupId] = id;
            await w.InsertAsync("org.departments",
            [
                ("id", id), ("name", name), ("normalized_name", name.Trim().ToUpperInvariant()),
                ("description", $"مجموعة OpenProject «{groupName}»."), ("is_active", true), ("is_default", false), .. Stamps(Now),
            ], ct);
        }

        // A user belongs to one department in IPM: the first of their groups (OpenProject users here are in one group at most).
        foreach (var membership in op.GroupUsers.GroupBy(g => g.UserId))
        {
            var groupsOfUser = membership.Select(m => m.GroupId).Order().ToList();
            userDepartment[membership.Key] = departmentOf[groupsOfUser[0]];
            if (groupsOfUser.Count > 1)
            {
                Notes.Add($"user {membership.Key} is in {groupsOfUser.Count} OpenProject groups; IPM department = group {groupsOfUser[0]}");
            }
        }
    }

    private async Task RolesAsync(Writer w, CancellationToken ct)
    {
        // The seven built-in roles exactly as the IPM seeder makes them (same ids, so the seeder adds nothing).
        string[] projectManager =
        [
            Permissions.ProjectsView, Permissions.ProjectsEdit, Permissions.ProjectsArchive, Permissions.ProjectsMembersManage, Permissions.VersionsManage,
            Permissions.TasksView, Permissions.TasksCreate, Permissions.TasksEdit, Permissions.TasksAssign, Permissions.TasksDelete,
            Permissions.WorkflowTransition, Permissions.ApprovalsRequest, Permissions.ApprovalsView, Permissions.ApprovalsDecide,
            Permissions.CommentsCreate, Permissions.CommentsEditOwn, Permissions.FilesUpload, Permissions.FilesDownload, Permissions.FilesDelete,
            Permissions.GitView, Permissions.GitSync, Permissions.DashboardView, Permissions.ReportsView, Permissions.ReportsExport,
            Permissions.WorkItemTypesView, Permissions.ProjectWorkItemTypesConfigure,
            Permissions.WorkItemRelationsView, Permissions.WorkItemRelationsCreate, Permissions.WorkItemRelationsDelete,
            Permissions.TimeLog, Permissions.TimeView, Permissions.TimeManage,
        ];
        string[] teamMember =
        [
            Permissions.ProjectsView, Permissions.TasksView, Permissions.TasksCreate, Permissions.TasksEdit, Permissions.WorkflowTransition,
            Permissions.ApprovalsRequest, Permissions.ApprovalsView, Permissions.CommentsCreate, Permissions.CommentsEditOwn,
            Permissions.FilesUpload, Permissions.FilesDownload, Permissions.GitView, Permissions.DashboardView, Permissions.WorkItemTypesView,
            Permissions.WorkItemRelationsView, Permissions.WorkItemRelationsCreate, Permissions.TimeLog,
        ];
        string[] approver =
        [
            Permissions.ProjectsView, Permissions.TasksView, Permissions.ApprovalsView, Permissions.ApprovalsDecide, Permissions.CommentsCreate,
            Permissions.FilesDownload, Permissions.GitView, Permissions.DashboardView, Permissions.ReportsView, Permissions.WorkItemRelationsView,
            Permissions.TimeView,
        ];
        string[] viewer = [Permissions.ProjectsView, Permissions.TasksView, Permissions.DashboardView, Permissions.WorkItemRelationsView, Permissions.TimeView];

        (Guid Id, string Key, string Name, string Description, string Scope, string[] Granted)[] builtIn =
        [
            (Ids.SystemAdmin, "system_admin", "مدير النظام", "الإعدادات العامة والأدوار وربط Git والتدقيق.", "system", [.. Permissions.All]),
            (Ids.Pmo, "pmo", "مكتب إدارة المشاريع", "إنشاء المشاريع ومتابعة لوحة المؤشرات.", "system",
                [Permissions.ProjectsCreate, Permissions.DashboardView, Permissions.ReportsView, Permissions.WorkItemTypesView, Permissions.StructureUpload]),
            (Ids.Staff, "staff", "موظف", "الوصول الأساسي للوحة القيادة.", "system", [Permissions.DashboardView, Permissions.StructureUpload]),
            (Ids.ProjectManager, "project_manager", "مدير مشروع", "إدارة المشروع والأعضاء والمهام ورفع طلبات الموافقة.", "project", projectManager),
            (Ids.Approver, "approver", "مشرف / معتمد", "مراجعة الطلبات في المرحلة المخصصة وإصدار القرار.", "project", approver),
            (Ids.TeamMember, "team_member", "عضو فريق", "تنفيذ المهام وتحديث الحقول والتعليق.", "project", teamMember),
            (Ids.Viewer, "viewer", "قارئ", "مشاهدة الموارد المخصصة فقط.", "project", viewer),
        ];
        foreach (var r in builtIn)
        {
            await InsertRoleAsync(w, r.Id, r.Key, r.Name, r.Description, r.Scope, true, r.Granted, ct);
        }

        // The OpenProject roles that people hold, with their permissions translated (the built-in "Non member" and "Anonymous" have no holders).
        var used = op.Members.SelectMany(m => m.RoleIds).ToHashSet();
        foreach (var role in op.Roles.Where(r => used.Contains(r.Id)))
        {
            var global = role.Type == "GlobalRole";
            var granted = Translate(role.Permissions, global);
            var id = Ids.Of("role", role.Id);
            roleIds[role.Id] = id;
            roleWeight[role.Id] = granted.Length;
            var key = "op_" + Text.Key(role.Name, $"role_{role.Id}");
            await InsertRoleAsync(
                w, id, key.Length > 40 ? key[..40] : key, role.Name, $"دور من OpenProject «{role.Name}»، صلاحياته مترجمة إلى صلاحيات IPM.",
                global ? "system" : "project", false, granted, ct);
        }
    }

    /// <summary>OpenProject permissions → IPM permissions (the closest meaning; what IPM has no notion of is left out).</summary>
    internal static string[] Translate(IReadOnlySet<string> p, bool global)
    {
        var set = new HashSet<string>();
        if (global)
        {
            set.Add(Permissions.DashboardView);
            if (p.Contains("add_project")) { set.Add(Permissions.ProjectsCreate); }
            if (p.Contains("create_user") || p.Contains("manage_user")) { set.Add(Permissions.PermissionsAssign); }
            return [.. Permissions.All.Where(set.Contains)];
        }

        if (p.Contains("view_project") || p.Contains("view_work_packages"))
        {
            set.UnionWith([Permissions.ProjectsView, Permissions.DashboardView, Permissions.WorkItemTypesView]);
        }

        if (p.Contains("view_work_packages"))
        {
            set.UnionWith([Permissions.TasksView, Permissions.FilesDownload, Permissions.WorkItemRelationsView]);
        }

        if (p.Contains("add_work_packages")) { set.Add(Permissions.TasksCreate); }
        if (p.Contains("edit_work_packages"))
        {
            // In OpenProject editing a work package includes its status, its assignee and removing its files.
            set.UnionWith([Permissions.TasksEdit, Permissions.TasksAssign, Permissions.WorkflowTransition, Permissions.FilesDelete]);
        }

        if (p.Contains("change_work_package_status")) { set.Add(Permissions.WorkflowTransition); }
        if (p.Contains("delete_work_packages")) { set.Add(Permissions.TasksDelete); }
        if (p.Contains("manage_work_package_relations")) { set.UnionWith([Permissions.WorkItemRelationsCreate, Permissions.WorkItemRelationsDelete]); }
        if (p.Contains("add_work_package_comments") || p.Contains("add_work_package_notes")) { set.Add(Permissions.CommentsCreate); }
        if (p.Contains("edit_own_work_package_comments") || p.Contains("edit_own_work_package_notes")) { set.Add(Permissions.CommentsEditOwn); }
        if (p.Contains("add_work_package_attachments")) { set.Add(Permissions.FilesUpload); }
        if (p.Contains("edit_project")) { set.Add(Permissions.ProjectsEdit); }
        if (p.Contains("archive_project")) { set.Add(Permissions.ProjectsArchive); }
        if (p.Contains("manage_members")) { set.Add(Permissions.ProjectsMembersManage); }
        if (p.Contains("manage_versions")) { set.Add(Permissions.VersionsManage); }
        if (p.Contains("manage_types")) { set.Add(Permissions.ProjectWorkItemTypesConfigure); }
        if (p.Contains("export_work_packages")) { set.UnionWith([Permissions.ReportsView, Permissions.ReportsExport]); }

        // Phase 3 (spec 16): meetings, documents and public views.
        set.UnionWith(Phase3Importer.PhaseThreeKeys(p));
        return [.. Permissions.All.Where(set.Contains)];
    }

    private static Task InsertRoleAsync(Writer w, Guid id, string key, string name, string description, string scope, bool builtIn, string[] granted, CancellationToken ct) =>
        w.InsertAsync("identity.roles",
        [
            ("id", id), ("key", key), ("name", name), ("description", description), ("scope", scope), ("is_built_in", builtIn),
            ("permissions", granted), ("denied", Array.Empty<string>()), .. Stamps(Now),
        ], ct);

    private async Task UsersAsync(Writer w, CancellationToken ct)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var emails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var globalRoles = op.Members.Where(m => m.ProjectId is null).GroupBy(m => m.UserId)
            .ToDictionary(g => g.Key, g => g.SelectMany(m => m.RoleIds).Where(roleIds.ContainsKey).Select(r => roleIds[r]).ToList());

        foreach (var u in op.Users.Where(u => u.Type == "User"))
        {
            var userName = Text.UserName(u.Login, taken);
            users[u.Id] = (Ids.Of("user", u.Id), userName);
        }

        // One stand-in for the authors OpenProject deleted, so their comments and files keep an author.
        deletedUser = Ids.Of("user/deleted");
        taken.Add("deleted.user");

        foreach (var u in op.Users.Where(u => u.Type == "User"))
        {
            var (id, userName) = users[u.Id];
            var name = Text.Clip($"{u.First.Trim()} {u.Last.Trim()}".Trim(), 100);
            var email = string.IsNullOrWhiteSpace(u.Mail) ? $"{userName}@openproject.local" : u.Mail.Trim();
            if (!emails.Add(email))
            {
                Notes.Add($"user {u.Login}: e-mail {email} is used twice, kept as {userName}@openproject.local");
                email = $"{userName}@openproject.local";
                emails.Add(email);
            }

            List<Guid> roles = u.Admin ? [Ids.SystemAdmin] : [Ids.Staff];
            roles.AddRange(globalRoles.GetValueOrDefault(u.Id) ?? []);
            if (u.Admin && admin == Guid.Empty)
            {
                admin = id;
            }

            var department = userDepartment.GetValueOrDefault(u.Id, Ids.DefaultDepartment);
            var password = u.PasswordHash is { Length: 60 } hash && hash.StartsWith("$2", StringComparison.Ordinal) ? hash : null;
            if (password is null)
            {
                Notes.Add($"user {u.Login}: no bcrypt password in OpenProject; an administrator must set one");
            }

            await InsertUserAsync(w, id, userName, name, email, [.. roles.Distinct()], u.Status == 1, password, department, u.CreatedAt, ct);
        }

        await InsertUserAsync(
            w, deletedUser, "deleted.user", "مستخدم محذوف (OpenProject)", "deleted.user@openproject.local", [Ids.Staff], false, null, Ids.DefaultDepartment, Now, ct);

        if (admin == Guid.Empty)
        {
            throw new InvalidOperationException("OpenProject has no administrator to become the IPM system administrator.");
        }
    }

    private static async Task InsertUserAsync(
        Writer w, Guid id, string userName, string name, string email, Guid[] roles, bool active, string? password, Guid department, DateTimeOffset createdAt,
        CancellationToken ct)
    {
        await w.InsertAsync("identity.users",
        [
            ("id", id), ("name", name), ("title", string.Empty), ("is_active", active), ("manager_id", null), ("role_ids", roles),
            ("must_change_password", false), .. Stamps(createdAt), ("user_name", userName), ("normalized_user_name", userName.ToUpperInvariant()),
            ("email", email), ("normalized_email", email.ToUpperInvariant()), ("email_confirmed", true), ("password_hash", password),
            ("security_stamp", Guid.NewGuid().ToString("N")), ("concurrency_stamp", Guid.NewGuid().ToString()), ("lockout_end", null),
            ("lockout_enabled", true), ("access_failed_count", 0), ("department_id", department),
        ], ct);
        await w.InsertAsync("org.department_memberships",
        [
            ("id", Ids.Of($"membership/{id}")), ("user_id", id), ("department_id", department), ("from_at", createdAt), ("to_at", null), ("changed_by", null),
        ], ct);
    }

    // ───────────────────────── configuration ─────────────────────────

    private async Task StatusesAsync(Writer w, CancellationToken ct)
    {
        // The project statuses are IPM's own (OpenProject has a "project status" only as health, see projects).
        (int N, string Key, string Name, string Color, string Category)[] projectStatuses =
        [
            (1, "pending", "قيد الإعداد", "#8a94a0", "not-started"), (2, "active", "نشط", "#1a7a5c", "active"),
            (3, "on_hold", "متوقف مؤقتاً", "#b7791f", "blocked"), (4, "completed", "مكتمل", "#2f6fb5", "done"),
            (5, "cancelled", "ملغى", "#c0392b", "cancelled"),
        ];
        foreach (var s in projectStatuses)
        {
            await InsertStatusAsync(w, Ids.Status(s.N), s.Key, s.Name, s.Color, s.Category, "project", s.N, true, null, ct);
        }

        // The work item statuses of OpenProject, on the IPM default keys where the meaning is the same, new keys otherwise.
        var known = new Dictionary<string, (string Key, int? Number, string Category)>
        {
            ["جديد"] = ("pending", 6, "not-started"),
            ["قيد التنفيذ"] = ("in_progress", 7, "active"),
            ["قيد الإختبار"] = ("in_review", 8, "active"),
            ["معلق"] = ("blocked", 9, "blocked"),
            ["أنتهت"] = ("completed", 10, "done"),
            ["مرفوض"] = ("rejected", 11, "cancelled"),
            ["قيد الدراسة"] = ("op_studying", null, "active"),
            ["تم التأكيد"] = ("op_confirmed", null, "active"),
            ["تم التطوير"] = ("op_developed", null, "active"),
            ["نجح الإختبار"] = ("op_test_passed", null, "active"),
            ["فشل الإختبار"] = ("op_test_failed", null, "active"),
        };
        var usedKeys = new HashSet<string>();
        var order = 1;
        foreach (var s in op.Statuses)
        {
            var (key, number, category) = known.TryGetValue(s.Name, out var k)
                ? k
                : ($"op_status_{s.Id}", null, s.IsClosed ? "done" : s.IsDefault ? "not-started" : "active");
            var id = number is { } n ? Ids.Status(n) : Ids.Of("status", s.Id);
            usedKeys.Add(key);
            statuses[s.Id] = (id, category, s.DoneRatio);
            await InsertStatusAsync(w, id, key, s.Name, Color(s.Color, "#8a94a0"), category, "work-item", order++, true, s.DoneRatio, ct);
        }

        // The IPM default keys OpenProject has no status for stay, switched off, so the seeder does not add them again.
        (int N, string Key, string Name, string Color, string Category)[] leftovers =
        [
            (6, "pending", "جديد", "#8a94a0", "not-started"), (7, "in_progress", "قيد التنفيذ", "#1a7a5c", "active"),
            (8, "in_review", "قيد المراجعة", "#7c5cbf", "active"), (9, "blocked", "محجوب", "#b7791f", "blocked"),
            (10, "completed", "مكتمل", "#2f6fb5", "done"), (11, "rejected", "مرفوض", "#a0522d", "cancelled"), (12, "cancelled", "ملغى", "#c0392b", "cancelled"),
        ];
        foreach (var s in leftovers.Where(l => !usedKeys.Contains(l.Key)))
        {
            await InsertStatusAsync(w, Ids.Status(s.N), s.Key, s.Name, s.Color, s.Category, "work-item", order++, false, null, ct);
        }
    }

    private static string Color(string? hex, string fallback) =>
        hex is { Length: 7 } && hex[0] == '#' && hex[1..].All(Uri.IsHexDigit) ? hex : fallback;

    private static Task InsertStatusAsync(
        Writer w, Guid id, string key, string name, string color, string category, string scope, int order, bool active, int? progress, CancellationToken ct) =>
        w.InsertAsync("config.statuses",
        [
            ("id", id), ("key", key), ("name", Text.Clip(name, 100)), ("description", string.Empty), ("color", color), ("category", category),
            ("scope", scope), ("sort_order", order), ("is_active", active), ("progress_percent", progress is { } p ? (short)p : null), .. Stamps(Now),
        ], ct);

    private async Task WorkflowsAndTypesAsync(Writer w, CancellationToken ct)
    {
        // The project workflow is IPM's default one.
        var p = Ids.Status;
        object[] projectTransitions =
        [
            Transition(p(1), p(2), approval: true), Transition(p(2), p(3)), Transition(p(3), p(2)), Transition(p(2), p(4), approval: true),
            Transition(p(1), p(5)), Transition(p(3), p(5)),
        ];
        await InsertWorkflowAsync(w, Ids.Workflow(1), "project_default", "سير عمل المشاريع", "project", [p(1), p(2), p(3), p(4), p(5)], p(1), projectTransitions, ct);

        var initial = op.Statuses.FirstOrDefault(s => s.IsDefault) ?? op.Statuses[0];
        var known = new Dictionary<string, (string Key, int? Number, string Icon)>
        {
            ["مرحلة"] = ("feature", 1, "feature"),
            ["مهمة"] = ("task", 2, "task"),
            ["مشكلة"] = ("bug", 3, "bug"),
            ["Milestone"] = ("milestone", 5, "milestone"),
            ["Summary task"] = ("op_summary_task", null, "story"),
            ["Epic"] = ("op_epic", null, "epic"),
            ["مهمة تنفيذية"] = ("op_exec_task", null, "subtask"),
            ["إدارة التحديات"] = ("op_challenges", null, "story"),
        };

        foreach (var t in op.Types)
        {
            var (key, number, _) = known.TryGetValue(t.Name, out var k) ? k : ($"op_type_{t.Id}", null, "task");
            types[t.Id] = (number is { } n ? Ids.Type(n) : Ids.Of("type", t.Id), key);
        }

        var allTypes = types.Values.Select(v => v.Id).Append(Ids.Type(4)).Distinct().ToArray();
        var order = 1;
        foreach (var t in op.Types)
        {
            var (typeId, key) = types[t.Id];
            var icon = known.TryGetValue(t.Name, out var k) ? k.Icon : "task";

            // OpenProject has a workflow per type and role; IPM one per type: the union of every role's moves (per role: phase 2).
            var moves = op.Workflows.Where(f => f.TypeId == t.Id && statuses.ContainsKey(f.OldStatusId) && statuses.ContainsKey(f.NewStatusId))
                .Select(f => (From: statuses[f.OldStatusId].Id, To: statuses[f.NewStatusId].Id)).Distinct().ToList();
            var inUse = op.WorkPackages.Where(wp => wp.TypeId == t.Id).Select(wp => statuses[wp.StatusId].Id);
            var members = moves.SelectMany(m => new[] { m.From, m.To }).Concat(inUse).Append(statuses[initial.Id].Id).Distinct()
                .OrderBy(id => op.Statuses.FindIndex(s => statuses[s.Id].Id == id)).ToArray();
            var (workflowId, workflowKey) = key switch
            {
                "task" => (Ids.Workflow(2), "standard"),
                "bug" => (Ids.Workflow(3), "bug"),
                _ => (Ids.Of("workflow", t.Id), Text.Clip("wf_" + key.Replace("op_", string.Empty, StringComparison.Ordinal), 31)),
            };
            await InsertWorkflowAsync(
                w, workflowId, workflowKey, $"سير عمل {t.Name}", "work-item", members, statuses[initial.Id].Id,
                [.. moves.Select(m => Transition(m.From, m.To))], ct);

            // Any type may be the child of any other, as in OpenProject.
            await InsertTypeAsync(w, typeId, key, t.Name, Color(t.Color, "#1a7a5c"), icon, order++, true, allTypes, workflowId, ct);
        }

        // IPM's default keys that no OpenProject type took, switched off (the seeder then adds nothing).
        var taken = types.Values.Select(v => v.Key).ToHashSet();
        (int N, string Key, string Name, string Color, string Icon)[] leftovers =
        [
            (1, "feature", "ميزة", "#7c5cbf", "feature"), (2, "task", "مهمة", "#1a7a5c", "task"), (3, "bug", "خطأ", "#c0392b", "bug"),
            (4, "subtask", "مهمة فرعية", "#2f6fb5", "subtask"), (5, "milestone", "معلم رئيسي", "#c9a24a", "milestone"),
        ];
        foreach (var t in leftovers.Where(l => !taken.Contains(l.Key)))
        {
            var standard = types.Values.Any(v => v.Key == "task") ? Ids.Workflow(2) : Ids.Of("workflow", op.Types[0].Id);
            await InsertTypeAsync(w, Ids.Type(t.N), t.Key, t.Name, t.Color, t.Icon, order++, false, [], standard, ct);
        }

        // The IPM default workflows no type took (kept for the seeder, with the initial status only).
        if (!types.Values.Any(v => v.Key == "task"))
        {
            await InsertWorkflowAsync(w, Ids.Workflow(2), "standard", "سير العمل القياسي", "work-item", [statuses[initial.Id].Id], statuses[initial.Id].Id, [], ct);
        }

        if (!types.Values.Any(v => v.Key == "bug"))
        {
            await InsertWorkflowAsync(w, Ids.Workflow(3), "bug", "سير عمل الأخطاء", "work-item", [statuses[initial.Id].Id], statuses[initial.Id].Id, [], ct);
        }
    }

    private static object Transition(Guid from, Guid to, bool approval = false) => new
    {
        fromStatusId = from,
        toStatusId = to,
        permission = (string?)null,
        requiresApproval = approval,
        requiresAssignee = false,
        blockedByOpenDependencies = false,
    };

    private static Task InsertWorkflowAsync(
        Writer w, Guid id, string key, string name, string scope, Guid[] statusIds, Guid initial, object[] transitions, CancellationToken ct) =>
        w.InsertAsync("config.workflows",
        [
            ("id", id), ("key", key), ("name", Text.Clip(name, 100)), ("scope", scope), ("status_ids", statusIds), ("initial_status_id", initial),
            ("transitions", Jsonb.Of(transitions)), .. Stamps(Now),
        ], ct);

    private static Task InsertTypeAsync(
        Writer w, Guid id, string key, string name, string color, string icon, int order, bool active, Guid[] children, Guid workflow, CancellationToken ct) =>
        w.InsertAsync("config.work_item_types",
        [
            ("id", id), ("key", key), ("name", Text.Clip(name, 100)), ("description", string.Empty), ("color", color), ("icon", icon),
            ("sort_order", order), ("is_active", active), ("fields", new Jsonb("[]")), ("allowed_child_type_ids", children), ("workflow_id", workflow),
            .. Stamps(Now),
        ], ct);

    private static async Task RelationTypesAsync(Writer w, CancellationToken ct)
    {
        (Guid Id, string Key, string Name, string Inverse, bool Directed, bool Acyclic)[] relationTypes =
        [
            (Ids.RelationType(1), "blocks", "يحجب", "محجوب بواسطة", true, true),
            (Ids.RelationType(2), "relates", "مرتبط بـ", "مرتبط بـ", false, false),
            (Ids.RelationType(3), "duplicates", "يكرر", "مكرر بواسطة", true, true),
            (Ids.Of("relation-type/follows"), "follows", "يلي", "يسبق", true, true),
        ];
        foreach (var r in relationTypes)
        {
            await w.InsertAsync("config.relation_types",
            [
                ("id", r.Id), ("key", r.Key), ("name", r.Name), ("inverse_name", r.Inverse), ("is_directed", r.Directed), ("is_acyclic", r.Acyclic),
                ("is_active", true), ("allowed_pairs", new Jsonb("[]")), .. Stamps(Now),
            ], ct);
        }
    }

    private async Task SettingsAsync(Writer w, CancellationToken ct)
    {
        // The IPM defaults, plus every file type OpenProject holds (so those files can be uploaded again), and progress from the status as there.
        var extensions = new List<string> { "pdf", "png", "jpg", "jpeg", "gif", "txt", "csv", "docx", "xlsx", "pptx", "zip" };
        foreach (var ext in op.Attachments.Select(a => CommentAttachment.ExtensionOf(a.FileName)).Where(e => e.Length is > 0 and <= 10))
        {
            if (!extensions.Contains(ext) && !Ipm.Domain.Config.SettingsValues.BlockedExtensions.Contains(ext) && ext.All(char.IsAsciiLetterOrDigit))
            {
                extensions.Add(ext);
            }
        }

        await w.InsertAsync("config.system_settings",
        [
            ("id", Ids.Settings), ("session_hours", 8), ("comment_edit_hours", 24), ("attachment_max_mb", 10), ("attachment_extensions", extensions.ToArray()),
            ("allow_cross_project_relations", false), ("allow_self_approval", false), ("time_zone", "Asia/Riyadh"), ("audit_retention_days", 2555),
            ("projects_private_by_default", true), ("progress_included_type_ids", Array.Empty<Guid>()), ("progress_mode", "status"), .. Stamps(Now),
        ], ct);
    }

    // ───────────────────────── projects ─────────────────────────

    private readonly Dictionary<long, (string Key, string Type, bool Multi)> projectFields = [];

    private async Task ProjectFieldsAsync(Writer w, CancellationToken ct)
    {
        var sectionIds = new Dictionary<long, Guid>();
        foreach (var s in op.Sections)
        {
            var id = Ids.Of("section", s.Id);
            sectionIds[s.Id] = id;
            await w.InsertAsync("config.project_field_sections",
            [
                ("id", id), ("name", Text.Clip(s.Name, 100)), ("normalized_name", Text.Clip(s.Name, 100).ToUpperInvariant()), ("sort_order", s.Position),
                ("is_active", true), .. Stamps(Now),
            ], ct);
        }

        var keys = new HashSet<string>();
        foreach (var f in op.CustomFields.Where(f => f.Type == "ProjectCustomField"))
        {
            var type = f.Format switch
            {
                "list" => "select",
                "user" => "user",
                "date" => "date",
                "int" or "float" => "number",
                "bool" => "boolean",
                _ => "text",
            };
            var key = Text.Key(f.Name, $"field_{f.Id}");
            for (var i = 2; !keys.Add(key); i++)
            {
                key = Text.Clip(Text.Key(f.Name, $"field_{f.Id}"), 28) + "_" + i.ToString(CultureInfo.InvariantCulture);
            }

            var multi = f.Multi && type is "select" or "user";
            projectFields[f.Id] = (key, type, multi);
            var options = type == "select"
                ? op.Options.Where(o => o.FieldId == f.Id).OrderBy(o => o.Position).Select(o => new { value = o.Value.Trim(), label = o.Value.Trim() }).DistinctBy(o => o.value).ToArray()
                : [];
            await w.InsertAsync("config.project_fields",
            [
                ("id", Ids.Of("project-field", f.Id)), ("key", key), ("label", Text.Clip(f.Name, 100)), ("type", type), ("is_multiple", multi),
                ("is_required", f.Required), ("section_id", f.SectionId is { } s && sectionIds.TryGetValue(s, out var sid) ? sid : null), ("sort_order", f.Position),
                ("options", Jsonb.Of(options)), ("hint", null), ("min", null), ("max", null), ("is_active", true), .. Stamps(Now),
            ], ct);
        }

        foreach (var f in op.CustomFields.Where(f => f.Type != "ProjectCustomField"))
        {
            var values = op.CustomValues.Count(v => v.FieldId == f.Id);
            Notes.Add($"custom field «{f.Name}» ({f.Type}) not imported: {values} values, no work item type uses it");
        }
    }

    /// <summary>Known OpenProject projects → readable unique IPM codes (their "Project ID" values repeat, so they cannot be used as they are).</summary>
    private static readonly Dictionary<long, string> CodeOverrides = new()
    {
        [7] = "RADPB101", [8] = "RADPB101AN", [9] = "RADPI1", [10] = "RADPA100", [11] = "RADPI2", [12] = "RADPA101", [13] = "RADPI3",
        [14] = "RADPAMOB", [15] = "RADPA102B", [16] = "RADPA102C", [17] = "RADPI4", [18] = "RADPI5", [19] = "RADPA102A", [21] = "RADPI6",
        [22] = "RADPAFIX", [23] = "RADPC100", [24] = "RADPCI", [25] = "RADPCI2", [26] = "RADPCI3", [27] = "RADPCI4", [28] = "RADPCI5",
        [29] = "RADPCI6", [30] = "RADPA106", [31] = "RADPA107",
    };

    private async Task ProjectsAsync(Writer w, CancellationToken ct)
    {
        var codes = new HashSet<string>(StringComparer.Ordinal);
        var projectIdField = op.CustomFields.FirstOrDefault(f => f.Type == "ProjectCustomField" && f.Name.Equals("Project ID", StringComparison.OrdinalIgnoreCase));
        var managerField = op.CustomFields.FirstOrDefault(f => f.Type == "ProjectCustomField" && f.Name.Equals("Project Manager", StringComparison.OrdinalIgnoreCase));
        var targetField = op.CustomFields.FirstOrDefault(f => f.Type == "ProjectCustomField" && f.Name.StartsWith("Target Finishing", StringComparison.OrdinalIgnoreCase));

        foreach (var p in op.Projects)
        {
            projectIds[p.Id] = Ids.Of("project", p.Id);
            var code = CodeOverrides.GetValueOrDefault(p.Id);
            if (code is null || !codes.Add(code))
            {
                var fromField = projectIdField is null ? null : op.CustomValues.FirstOrDefault(v => v.CustomizedType == "Project" && v.CustomizedId == p.Id && v.FieldId == projectIdField.Id)?.Value;
                code = MakeCode(fromField ?? p.Identifier, codes);
            }

            projectCodes[p.Id] = code;
        }

        foreach (var p in op.Projects)
        {
            var id = projectIds[p.Id];
            var wps = op.WorkPackages.Where(wp => wp.ProjectId == p.Id).ToList();
            var start = DateOnly.FromDateTime(p.CreatedAt.UtcDateTime);
            var earliest = wps.Select(wp => wp.StartDate).Where(d => d is not null).Min();
            if (earliest is { } e && e < start)
            {
                start = e;
            }

            var target = targetField is null ? null : Value(p.Id, targetField.Id);
            DateOnly end;
            if (target is not null && DateOnly.TryParseExact(target, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) && t >= start)
            {
                end = t;
            }
            else
            {
                var latest = wps.Select(wp => wp.DueDate).Where(d => d is not null).Max();
                end = latest is { } l && l >= start ? l : start.AddYears(1);
            }

            // Members: one IPM role each, the OpenProject role that grants the most (two people held two roles).
            var members = op.Members.Where(m => m.ProjectId == p.Id && users.ContainsKey(m.UserId)).GroupBy(m => m.UserId)
                .Select(g =>
                {
                    var roles = g.SelectMany(m => m.RoleIds).Where(roleIds.ContainsKey).ToList();
                    if (roles.Count > 1)
                    {
                        Notes.Add($"project {projectCodes[p.Id]}: {users[g.Key].UserName} had {roles.Count} roles; kept the widest");
                    }

                    var best = roles.OrderByDescending(r => roleWeight[r]).First();
                    return (User: users[g.Key].Id, Role: roleIds[best], Since: g.Min(m => m.CreatedAt));
                }).ToList();

            // The owner: the "Project Manager" field when that person is a member, else the first member with the widest role, else the administrator.
            var manager = managerField is null ? null : Value(p.Id, managerField.Id);
            Guid owner;
            if (manager is not null && long.TryParse(manager, CultureInfo.InvariantCulture, out var mid) && users.TryGetValue(mid, out var mu) && members.Exists(m => m.User == mu.Id))
            {
                owner = mu.Id;
            }
            else if (members.Count > 0)
            {
                owner = members.OrderByDescending(m => roleIds.FirstOrDefault(r => r.Value == m.Role) is { Key: var k } ? roleWeight.GetValueOrDefault(k) : 0).First().User;
            }
            else
            {
                owner = admin;
            }

            if (!members.Exists(m => m.User == owner))
            {
                members.Add((owner, Ids.ProjectManager, Now));
                Notes.Add($"project {projectCodes[p.Id]}: the owner was added as project manager");
            }

            var typeIds = op.ProjectTypes.Where(pt => pt.ProjectId == p.Id).Select(pt => pt.TypeId)
                .Concat(wps.Select(wp => wp.TypeId)).Distinct().Where(types.ContainsKey).Select(tid => types[tid].Id).ToList();
            if (typeIds.Count == 0)
            {
                typeIds = [.. types.Values.Select(v => v.Id)];
            }

            var defaultType = types.Values.FirstOrDefault(v => v.Key == "task") is { Id: var task } && typeIds.Contains(task) ? task : typeIds[0];
            var (statusNumber, health) = p.StatusCode switch
            {
                0 => (2, "on-track"),
                1 => (2, "at-risk"),
                2 => (2, "off-track"),
                3 => (1, "not-started"),
                4 => (4, "finished"),
                5 => (5, "discontinued"),
                _ => (2, (string?)null),
            };

            await w.InsertAsync("projects.projects",
            [
                ("id", id), ("code", projectCodes[p.Id]), ("name", Text.Clip(p.Name, 200)), ("description", Text.Clip(Text.Plain(p.Description).Trim(), 4000)),
                ("owner_id", owner), ("status_id", Ids.Status(statusNumber)), ("start_date", start), ("end_date", end), ("is_archived", !p.Active),
                ("allowed_type_ids", typeIds.ToArray()), ("default_type_id", defaultType), ("workflow_overrides", new Jsonb("[]")), ("members_revision", 0),
                .. Stamps(p.CreatedAt, null, p.UpdatedAt), ("ref_pattern", null), ("parent_id", p.ParentId is { } parent ? projectIds[parent] : null),
                ("fields", Jsonb.Of(FieldsOf(p.Id))), ("health", health), ("health_note", Text.Clip(Text.Plain(p.StatusExplanation).Trim(), 4000)),
                ("health_updated_at", health is null && p.StatusExplanation.Length == 0 ? null : p.UpdatedAt), ("health_updated_by", null),
            ], ct);

            foreach (var m in members)
            {
                await w.InsertAsync("projects.project_members",
                [
                    ("id", Ids.Of($"member/{p.Id}/{m.User}")), ("project_id", id), ("user_id", m.User), ("role_id", m.Role), .. Stamps(m.Since),
                ], ct);
            }

            if (p.Description.Length > 4000)
            {
                Notes.Add($"project {projectCodes[p.Id]}: description cut to 4000 characters");
            }
        }
    }

    private string? Value(long projectId, long fieldId) =>
        op.CustomValues.FirstOrDefault(v => v.CustomizedType == "Project" && v.CustomizedId == projectId && v.FieldId == fieldId)?.Value;

    private Dictionary<string, object> FieldsOf(long projectId)
    {
        var result = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var group in op.CustomValues.Where(v => v.CustomizedType == "Project" && v.CustomizedId == projectId && projectFields.ContainsKey(v.FieldId)).GroupBy(v => v.FieldId))
        {
            var (key, type, multi) = projectFields[group.Key];
            var values = group.Select(v => type switch
                {
                    "select" => op.Options.FirstOrDefault(o => o.Id.ToString(CultureInfo.InvariantCulture) == v.Value)?.Value.Trim(),
                    "user" => long.TryParse(v.Value, CultureInfo.InvariantCulture, out var uid) && users.TryGetValue(uid, out var u) ? u.Id.ToString() : null,
                    _ => v.Value,
                })
                .Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!).Distinct().ToList();
            if (values.Count == 0)
            {
                continue;
            }

            if (multi)
            {
                result[key] = values;
            }
            else if (type == "number" && decimal.TryParse(values[0], NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
            {
                result[key] = number;
            }
            else if (type == "boolean")
            {
                result[key] = values[0] is "1" or "t" or "true";
            }
            else
            {
                result[key] = values[0];
            }
        }

        return result;
    }

    private static string MakeCode(string source, HashSet<string> taken)
    {
        var letters = new string([.. source.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit)]);
        if (letters.Length == 0 || !char.IsAsciiLetter(letters[0]))
        {
            letters = "P" + letters;
        }

        var code = letters.Length > 10 ? letters[..10] : letters.PadRight(2, '0');
        for (var i = 2; !taken.Add(code); i++)
        {
            var suffix = i.ToString(CultureInfo.InvariantCulture);
            code = (letters.Length + suffix.Length > 10 ? letters[..(10 - suffix.Length)] : letters) + suffix;
        }

        return code;
    }

    private async Task VersionsAsync(Writer w, CancellationToken ct)
    {
        foreach (var v in op.Versions)
        {
            var id = Ids.Of("version", v.Id);
            versions[v.Id] = id;
            var status = v.Status is "locked" or "closed" ? v.Status : "open";
            var due = v.DueDate is { } d && v.StartDate is { } s && d < s ? s : v.DueDate;
            await w.InsertAsync("projects.versions",
            [
                ("id", id), ("project_id", projectIds[v.ProjectId]), ("name", Text.Clip(v.Name.Trim(), 60)), ("normalized_name", Text.Clip(v.Name.Trim(), 60).ToUpperInvariant()),
                ("description", Text.Clip(Text.Plain(v.Description).Trim(), 2000)), ("start_date", v.StartDate), ("due_date", due), ("status", status),
                .. Stamps(v.CreatedAt, null, v.UpdatedAt),
            ], ct);
        }
    }

    // ───────────────────────── work ─────────────────────────

    private async Task WorkItemsAsync(Writer w, CancellationToken ct)
    {
        var priorities = op.Priorities.ToDictionary(p => p.Key, p => p.Value switch
        {
            "منخفضة" or "Low" => "low",
            "مرتفعة" or "High" => "high",
            "حالي" or "Immediate" or "Urgent" => "critical",
            _ => "medium",
        });

        foreach (var wp in op.WorkPackages)
        {
            items[wp.Id] = Ids.Of("work-item", wp.Id);
        }

        // Parents before their children (the parent column points back into the same table).
        var ordered = new List<OpWorkPackage>();
        var placed = new HashSet<long>();
        var byId = op.WorkPackages.ToDictionary(wp => wp.Id);
        void Place(OpWorkPackage wp)
        {
            if (placed.Contains(wp.Id))
            {
                return;
            }

            if (wp.ParentId is { } parent && byId.TryGetValue(parent, out var up) && !placed.Contains(parent))
            {
                placed.Add(wp.Id); // breaks a cycle in the data, if there ever was one
                Place(up);
                placed.Remove(wp.Id);
            }

            placed.Add(wp.Id);
            ordered.Add(wp);
        }

        foreach (var wp in op.WorkPackages)
        {
            Place(wp);
        }

        var counters = new Dictionary<long, int>();
        foreach (var wp in ordered)
        {
            var status = statuses[wp.StatusId];
            var title = wp.Subject.Trim();
            var description = Text.Plain(Text.AttachmentLinks(wp.Description, fileNames));
            if (title.Length > 200)
            {
                description = title + "\n\n" + description;
                title = title[..197] + "...";
            }

            decimal? estimate = wp.EstimatedHours is { } e ? Math.Round((decimal)e, 2) : null;
            decimal? remaining = wp.RemainingHours is { } r ? Math.Round((decimal)r, 2) : null;
            if (estimate is { } est && remaining is { } rem && rem > est)
            {
                Notes.Add($"#{wp.Id}: remaining {rem} > estimate {est}; remaining set to the estimate");
                remaining = est;
            }

            var completedAt = status.Category == "done" ? CompletedAt(wp) : (DateTimeOffset?)null;
            var assignees = wp.AssignedTo is { } a && users.TryGetValue(a, out var au) ? new[] { au.Id } : [];
            var start = wp.StartDate;
            var due = wp.DueDate is { } d && start is { } s && d < s ? s : wp.DueDate;
            await w.InsertAsync("work.work_items",
            [
                ("id", items[wp.Id]), ("project_id", projectIds[wp.ProjectId]), ("number", (int)wp.Id),
                ("ref", $"{projectCodes[wp.ProjectId]}-{wp.Id.ToString(CultureInfo.InvariantCulture)}"), ("type_id", types[wp.TypeId].Id),
                ("title", title), ("description", Text.Clip(description, WorkItem.DescriptionMaxLength)), ("status_id", status.Id),
                ("priority", priorities.GetValueOrDefault(wp.PriorityId, "medium")), ("start_date", start), ("due_date", due),
                ("parent_id", wp.ParentId is { } parent && items.TryGetValue(parent, out var pid) ? pid : null), ("assignee_ids", assignees),
                ("fields", new Jsonb("{}")), ("is_archived", false), .. Stamps(wp.CreatedAt, UserOf(wp.AuthorId), wp.UpdatedAt), ("completed_at", completedAt),
                ("accountable_id", wp.Responsible is { } acc && users.TryGetValue(acc, out var accu) ? accu.Id : null),
                ("version_id", wp.VersionId is { } v && versions.TryGetValue(v, out var vid) ? vid : null),
                ("estimate_hours", estimate), ("remaining_hours", remaining),
                ("progress_percent", wp.DoneRatio is { } dr ? (short)Math.Clamp(dr, 0, 100) : null),
            ], ct);

            counters[wp.ProjectId] = Math.Max(counters.GetValueOrDefault(wp.ProjectId), (int)wp.Id);
            if (description.Length > WorkItem.DescriptionMaxLength)
            {
                Notes.Add($"#{wp.Id}: description cut to {WorkItem.DescriptionMaxLength} characters");
            }

            // The current assignee, since the journal that gave them the item.
            if (assignees.Length == 1)
            {
                var journals = op.Journals.Where(j => j.WorkPackageId == wp.Id).OrderBy(j => j.Version).ToList();
                var since = journals.LastOrDefault(j => j.AssignedTo == wp.AssignedTo && (journals.IndexOf(j) == 0 || journals[journals.IndexOf(j) - 1].AssignedTo != wp.AssignedTo));
                await w.InsertAsync("work.work_item_assignments",
                [
                    ("id", Ids.Of("assignment", wp.Id)), ("work_item_id", items[wp.Id]), ("project_id", projectIds[wp.ProjectId]), ("user_id", assignees[0]),
                    ("department_id", userDepartment.GetValueOrDefault(wp.AssignedTo!.Value, Ids.DefaultDepartment)), ("assigned_at", since?.CreatedAt ?? wp.CreatedAt),
                    ("assigned_by", since is null ? null : UserOf(since.UserId)), ("unassigned_at", null), ("unassigned_by", null), .. Stamps(since?.CreatedAt ?? wp.CreatedAt),
                ], ct);
            }
        }

        foreach (var (projectId, last) in counters)
        {
            await w.InsertAsync("work.project_counters", [("project_id", projectIds[projectId]), ("last_number", last)], ct);
        }
    }

    private DateTimeOffset CompletedAt(OpWorkPackage wp)
    {
        var journals = op.Journals.Where(j => j.WorkPackageId == wp.Id).OrderBy(j => j.Version).ToList();
        for (var i = journals.Count - 1; i >= 0; i--)
        {
            if (i == 0 || statuses[journals[i - 1].StatusId].Category != "done")
            {
                return statuses[journals[i].StatusId].Category == "done" ? journals[i].CreatedAt : wp.UpdatedAt;
            }
        }

        return wp.UpdatedAt;
    }

    /// <summary>Every status move of the journals, with who and when (and the note written with it).</summary>
    private async Task HistoryAsync(Writer w, CancellationToken ct)
    {
        foreach (var group in op.Journals.GroupBy(j => j.WorkPackageId))
        {
            if (!items.ContainsKey(group.Key))
            {
                continue;
            }

            OpJournal? previous = null;
            foreach (var j in group.OrderBy(j => j.Version))
            {
                if (previous is not null && previous.StatusId != j.StatusId)
                {
                    await w.InsertAsync("work.work_item_status_changes",
                    [
                        ("id", Ids.Of("status-change", j.Id)), ("work_item_id", items[group.Key]), ("from_status_id", statuses[previous.StatusId].Id),
                        ("to_status_id", statuses[j.StatusId].Id), ("actor_id", UserOf(j.UserId)),
                        ("comment", j.Notes.Trim().Length == 0 ? null : Text.Clip(Text.Plain(Text.Mentions(j.Notes.Trim(), users, new HashSet<Guid>())).Trim(), 1000)), ("at", j.CreatedAt), ("approval_overridden", false),
                    ], ct);
                }

                previous = j;
            }
        }
    }

    private async Task WatchersAsync(Writer w, CancellationToken ct)
    {
        foreach (var (wpId, userId) in op.Watchers.Distinct())
        {
            if (!items.TryGetValue(wpId, out var item) || !users.TryGetValue(userId, out var u))
            {
                continue;
            }

            var since = op.WorkPackages.First(wp => wp.Id == wpId).CreatedAt;
            await w.InsertAsync("work.work_item_watchers",
                [("id", Ids.Of($"watcher/{wpId}/{userId}")), ("work_item_id", item), ("user_id", u.Id), ("created_at", since), ("created_by", u.Id)], ct);
        }
    }

    private async Task RelationsAsync(Writer w, CancellationToken ct)
    {
        var typeIds = new Dictionary<string, Guid>
        {
            ["blocks"] = Ids.RelationType(1),
            ["relates"] = Ids.RelationType(2),
            ["duplicates"] = Ids.RelationType(3),
            ["follows"] = Ids.Of("relation-type/follows"),
        };
        var seen = new HashSet<(Guid, Guid, Guid)>();
        foreach (var r in op.Relations)
        {
            if (!typeIds.TryGetValue(r.Type, out var typeId) || !items.TryGetValue(r.FromId, out var source) || !items.TryGetValue(r.ToId, out var target) || source == target)
            {
                Notes.Add($"relation {r.Id} ({r.Type}) not imported");
                continue;
            }

            if (!seen.Add((typeId, source, target)))
            {
                continue;
            }

            var at = op.WorkPackages.First(wp => wp.Id == r.FromId).UpdatedAt;
            await w.InsertAsync("work.work_item_relations",
                [("id", Ids.Of("relation", r.Id)), ("source_id", source), ("target_id", target), ("relation_type_id", typeId), .. Stamps(at)], ct);

            // IPM links have no description: it is kept as a comment on the source item.
            if (r.Description.Length > 0)
            {
                var target_ = op.WorkPackages.First(wp => wp.Id == r.ToId);
                await InsertCommentAsync(
                    w, Ids.Of("relation-note", r.Id), items[r.FromId], admin,
                    $"وصف الرابط مع #{r.ToId} «{target_.Subject.Trim()}» (من OpenProject): {r.Description}", [], at, ct);
            }
        }
    }

    private async Task AttachmentsAsync(Writer w, CancellationToken ct)
    {
        foreach (var a in op.Attachments.Where(a => a.ContainerType == "WorkPackage" && a.ContainerId is { } c && items.ContainsKey(c)))
        {
            var wp = op.WorkPackages.First(x => x.Id == a.ContainerId);
            var id = Ids.Of("attachment", a.Id);
            var key = WorkItemAttachment.StorageKeyFor(id, a.CreatedAt);
            var (size, sha) = Stored(a, key);
            await w.InsertAsync("work.work_item_attachments",
            [
                ("id", id), ("work_item_id", items[wp.Id]), ("project_id", projectIds[wp.ProjectId]), ("file_name", fileNames[a.Id]),
                ("content_type", CommentAttachment.ContentTypeOf(CommentAttachment.ExtensionOf(fileNames[a.Id]))), ("size_bytes", size), ("sha256", sha),
                ("storage_key", key), ("description", Text.Clip(a.Description.Trim(), WorkItemAttachment.DescriptionMaxLength)), ("uploaded_by", UserOf(a.AuthorId)),
                ("deleted_at", null), ("deleted_by", null), .. Stamps(a.CreatedAt, UserOf(a.AuthorId)),
            ], ct);
        }

        foreach (var a in op.Attachments.Where(a => a.ContainerType is "Principal" or "Grids::Grid"))
        {
            Notes.Add($"attachment {a.Id} ({a.ContainerType} «{a.FileName}») not imported: {(a.ContainerType == "Principal" ? "a profile picture (IPM shows none)" : "a dashboard widget file")}");
        }
    }

    /// <summary>The OpenProject file on disk: checked, hashed, and queued for the IPM store. A missing file stops the import (nothing may be lost silently).</summary>
    private (long Size, string Sha256) Stored(OpAttachment a, string key)
    {
        var path = Path.Combine(filesRoot, "attachment", "file", a.Id.ToString(CultureInfo.InvariantCulture), a.DiskFile);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"OpenProject file of attachment {a.Id} («{a.FileName}») is missing", path);
        }

        using var stream = File.OpenRead(path);
        var sha = Convert.ToHexStringLower(SHA256.HashData(stream));
        Files.Add(new PendingFile(key, path, CommentAttachment.ContentTypeOf(CommentAttachment.ExtensionOf(fileNames[a.Id]))));
        return (stream.Length, sha);
    }

    private async Task CommentsAsync(Writer w, CancellationToken ct)
    {
        var journalFiles = op.Attachments.Where(a => a.ContainerType == "Journal" && a.ContainerId is not null).GroupBy(a => a.ContainerId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(a => a.Id).ToList());

        foreach (var j in op.Journals.Where(j => items.ContainsKey(j.WorkPackageId) && (j.Notes.Trim().Length > 0 || journalFiles.ContainsKey(j.Id))))
        {
            var mentioned = new HashSet<Guid>();
            var body = Text.Plain(Text.AttachmentLinks(Text.Mentions(j.Notes.Trim(), users, mentioned), fileNames)).Trim();
            if (body.Length > Comment.StoredBodyMaxLength)
            {
                Notes.Add($"comment {j.Id}: cut to {Comment.StoredBodyMaxLength} characters");
                body = body[..Comment.StoredBodyMaxLength];
            }

            var commentId = Ids.Of("comment", j.Id);
            await InsertCommentAsync(w, commentId, items[j.WorkPackageId], UserOf(j.UserId), body, [.. mentioned], j.CreatedAt, ct);

            var position = 0;
            foreach (var a in journalFiles.GetValueOrDefault(j.Id) ?? [])
            {
                var wp = op.WorkPackages.First(x => x.Id == j.WorkPackageId);
                var id = Ids.Of("attachment", a.Id);
                var key = CommentAttachment.StorageKeyFor(id, a.CreatedAt);
                var (size, sha) = Stored(a, key);
                await w.InsertAsync("work.comment_attachments",
                [
                    ("id", id), ("comment_id", commentId), ("project_id", projectIds[wp.ProjectId]), ("position", position++), ("file_name", fileNames[a.Id]),
                    ("content_type", CommentAttachment.ContentTypeOf(CommentAttachment.ExtensionOf(fileNames[a.Id]))), ("size_bytes", size), ("sha256", sha),
                    ("storage_key", key), ("uploaded_by", UserOf(a.AuthorId)), .. Stamps(a.CreatedAt, UserOf(a.AuthorId)),
                ], ct);
            }
        }

        var orphans = op.Attachments.Count(a => a.ContainerType == "Journal" && (a.ContainerId is null || !op.Journals.Exists(j => j.Id == a.ContainerId)));
        if (orphans > 0)
        {
            Notes.Add($"{orphans} comment files belong to a journal that is not a work package comment; not imported");
        }
    }

    private static Task InsertCommentAsync(Writer w, Guid id, Guid workItem, Guid author, string body, Guid[] mentioned, DateTimeOffset at, CancellationToken ct) =>
        w.InsertAsync("work.comments",
        [
            ("id", id), ("subject_type", "work-item"), ("subject_id", workItem), ("author_id", author), ("body", body), ("is_edited", false),
            ("is_deleted", false), ("revisions", Jsonb.Of(new[] { new { body, editedAt = at } })), ("mentioned_user_ids", mentioned), .. Stamps(at, author),
        ], ct);
}
