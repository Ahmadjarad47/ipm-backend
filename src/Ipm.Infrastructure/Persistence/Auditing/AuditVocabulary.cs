using System.Text.Json;
using Ipm.Application.Abstractions.Auditing;
using Ipm.Domain.Identity;

namespace Ipm.Infrastructure.Persistence.Auditing;

/// <summary>
/// Spec 08 R1: names the raw rows of <c>audit_log</c>. A table, the kind of change and (for updates) a column that changed give a fixed action key
/// such as <c>workItem.transition</c>; the first matching rule wins, and the last rule of a table is its plain "created / updated / deleted".
/// </summary>
internal static class AuditVocabulary
{
    internal sealed record Rule(string Table, AuditAction Action, string? Column, string Key, string SubjectType, string Label);

    internal static readonly IReadOnlyList<Rule> Rules =
    [
        new("projects.projects", AuditAction.Insert, null, "project.created", "project", "أنشأ مشروعًا"),
        new("projects.projects", AuditAction.Update, "isArchived", "project.archived", "project", "أرشف أو استعاد مشروعًا"),
        new("projects.projects", AuditAction.Update, "statusId", "project.transition", "project", "غيّر حالة مشروع"),
        new("projects.projects", AuditAction.Update, null, "project.updated", "project", "عدّل مشروعًا"),
        new("projects.projects", AuditAction.Delete, null, "project.deleted", "project", "حذف مشروعًا"),
        new("projects.project_members", AuditAction.Insert, null, "project.members", "project", "عدّل أعضاء مشروع"),
        new("projects.project_members", AuditAction.Update, null, "project.members", "project", "عدّل أعضاء مشروع"),
        new("projects.project_members", AuditAction.Delete, null, "project.members", "project", "عدّل أعضاء مشروع"),
        new("work.work_items", AuditAction.Insert, null, "workItem.created", "workItem", "أنشأ عمل"),
        new("work.work_items", AuditAction.Update, "statusId", "workItem.transition", "workItem", "غيّر حالة عمل"),
        new("work.work_items", AuditAction.Update, "assigneeIds", "workItem.assigned", "workItem", "غيّر المكلّفين"),
        new("work.work_items", AuditAction.Update, "parentId", "workItem.parent", "workItem", "غيّر العمل الأب"),
        new("work.work_items", AuditAction.Update, "accountableId", "workItem.accountable", "workItem", "غيّر مسؤول عمل"),
        new("work.work_items", AuditAction.Update, "typeId", "workItem.typeChanged", "workItem", "غيّر نوع عمل"),
        new("work.work_items", AuditAction.Update, null, "workItem.updated", "workItem", "عدّل عمل"),
        new("work.work_items", AuditAction.Delete, null, "workItem.deleted", "workItem", "حذف عمل"),
        new("work.work_item_assignments", AuditAction.Insert, null, "workItem.assignment_added", "workItem", "كلّف موظفًا"),
        new("work.work_item_assignments", AuditAction.Update, "unassignedAt", "workItem.assignment_removed", "workItem", "أنهى تكليف موظف"),
        new("work.work_item_relations", AuditAction.Insert, null, "relation.created", "relation", "أنشأ رابطًا"),
        new("work.work_item_relations", AuditAction.Update, null, "relation.updated", "relation", "عدّل رابطًا"),
        new("work.work_item_relations", AuditAction.Delete, null, "relation.deleted", "relation", "حذف رابطًا"),
        new("work.comments", AuditAction.Insert, null, "comment.created", "comment", "أضاف تعليقًا"),
        new("work.comments", AuditAction.Update, "isDeleted", "comment.deleted", "comment", "حذف تعليقًا"),
        new("work.comments", AuditAction.Update, null, "comment.edited", "comment", "عدّل تعليقًا"),
        new("work.comments", AuditAction.Delete, null, "comment.deleted", "comment", "حذف تعليقًا"),
        new("work.comment_attachments", AuditAction.Insert, null, "commentAttachment.created", "comment", "أرفق ملفًا بتعليق"),
        new(AuditFeed.CommentAttachmentDownloads, AuditAction.Insert, null, "commentAttachment.downloaded", "comment", "نزّل مرفق تعليق"),
        new("work.work_item_attachments", AuditAction.Insert, null, "workItemAttachment.created", "workItem", "أرفق ملفًا بعمل"),
        new("work.work_item_attachments", AuditAction.Update, "deletedAt", "workItemAttachment.deleted", "workItem", "حذف مرفق عمل"),
        new(AuditFeed.WorkItemAttachmentDownloads, AuditAction.Insert, null, "workItemAttachment.downloaded", "workItem", "نزّل مرفق عمل"),
        new("work.meetings", AuditAction.Insert, null, "meeting.created", "project", "أنشأ اجتماعًا"),
        new("work.meetings", AuditAction.Update, "state", "meeting.state", "project", "أغلق اجتماعًا أو أعاد فتحه"),
        new("work.meetings", AuditAction.Update, null, "meeting.updated", "project", "عدّل اجتماعًا"),
        new("work.meetings", AuditAction.Delete, null, "meeting.deleted", "project", "حذف اجتماعًا"),
        new("projects.documents", AuditAction.Insert, null, "document.created", "project", "أنشأ مستندًا"),
        new("projects.documents", AuditAction.Update, "deletedAt", "document.deleted", "project", "حذف مستندًا"),
        new("projects.documents", AuditAction.Update, null, "document.updated", "project", "عدّل مستندًا"),
        new("projects.document_attachments", AuditAction.Insert, null, "documentAttachment.created", "project", "أرفق ملفًا بمستند"),
        new("projects.document_attachments", AuditAction.Update, "deletedAt", "documentAttachment.deleted", "project", "حذف مرفق مستند"),
        new(AuditFeed.DocumentAttachmentDownloads, AuditAction.Insert, null, "documentAttachment.downloaded", "project", "نزّل مرفق مستند"),
        new("config.document_types", AuditAction.Insert, null, "document-type.created", "settings", "أنشأ نوع مستند"),
        new("config.document_types", AuditAction.Update, null, "document-type.updated", "settings", "عدّل نوع مستند"),
        new("work.saved_views", AuditAction.Insert, null, "view.created", "settings", "حفظ عرضًا"),
        new("work.saved_views", AuditAction.Update, null, "view.updated", "settings", "عدّل عرضًا محفوظًا"),
        new("work.saved_views", AuditAction.Delete, null, "view.deleted", "settings", "حذف عرضًا محفوظًا"),
        new("projects.versions", AuditAction.Insert, null, "version.created", "project", "أنشأ إصدارًا"),
        new("projects.versions", AuditAction.Update, null, "version.updated", "project", "عدّل إصدارًا"),
        new("projects.versions", AuditAction.Delete, null, "version.deleted", "project", "حذف إصدارًا"),
        new("config.project_fields", AuditAction.Insert, null, "project-field.created", "settings", "أنشأ حقل مشروع"),
        new("config.project_fields", AuditAction.Update, null, "project-field.updated", "settings", "عدّل حقل مشروع"),
        new("config.project_field_sections", AuditAction.Insert, null, "project-field-section.created", "settings", "أنشأ قسم حقول مشروع"),
        new("config.project_field_sections", AuditAction.Update, null, "project-field-section.updated", "settings", "عدّل قسم حقول مشروع"),
        new("approvals.approval_requests", AuditAction.Insert, null, "approval.submitted", "approval", "قدّم طلب موافقة"),
        new("approvals.approval_requests", AuditAction.Update, null, "approval.updated", "approval", "حدّث طلب موافقة"),
        new("approvals.approval_templates", AuditAction.Insert, null, "approval-template.created", "approval-template", "أنشأ قالب موافقة"),
        new("approvals.approval_templates", AuditAction.Update, null, "approval-template.updated", "approval-template", "عدّل قالب موافقة"),
        new("approvals.delegations", AuditAction.Insert, null, "delegation.created", "delegation", "أنشأ تفويضًا"),
        new("approvals.delegations", AuditAction.Update, null, "delegation.updated", "delegation", "عدّل تفويضًا"),
        new("git.repositories", AuditAction.Insert, null, "git.connected", "git", "ربط مستودع Git"),
        new("git.repositories", AuditAction.Update, "isConnected", "git.disconnected", "git", "فصل مستودع Git"),
        new("git.repositories", AuditAction.Update, null, "git.updated", "git", "عدّل مستودع Git"),
        new("git.git_events", AuditAction.Insert, null, "git.event", "git", "سجّل حدث Git"),
        new("git.git_events", AuditAction.Update, null, "git.linked", "git", "حدّث ربط حدث Git"),
        new("identity.users", AuditAction.Insert, null, "user.created", "user", "أنشأ مستخدمًا"),
        new("identity.users", AuditAction.Update, "departmentId", "user.transferred", "user", "نقل موظفًا إلى قسم آخر"),
        new("identity.users", AuditAction.Update, null, "user.updated", "user", "عدّل بيانات مستخدم"),
        new("org.departments", AuditAction.Insert, null, "department.created", "department", "أنشأ قسمًا"),
        new("org.departments", AuditAction.Update, "isActive", "department.activation", "department", "فعّل أو عطّل قسمًا"),
        new("org.departments", AuditAction.Update, null, "department.updated", "department", "عدّل قسمًا"),
        new("org.department_folders", AuditAction.Insert, null, "departmentFolder.created", "departmentFolder", "أنشأ فولدرًا في هيكلية قسم"),
        new("org.department_folders", AuditAction.Update, "deletedAt", "departmentFolder.deleted", "departmentFolder", "حذف فولدرًا من هيكلية قسم"),
        new("org.department_folders", AuditAction.Update, null, "departmentFolder.renamed", "departmentFolder", "غيّر اسم فولدر في هيكلية قسم"),
        new("org.department_files", AuditAction.Insert, null, "departmentFile.uploaded", "departmentFile", "رفع ملفًا إلى هيكلية قسم"),
        new("org.department_files", AuditAction.Update, "deletedAt", "departmentFile.deleted", "departmentFile", "حذف ملفًا من هيكلية قسم"),
        new("org.department_file_downloads", AuditAction.Insert, null, "departmentFile.downloaded", "departmentFile", "طلب رابط تنزيل ملف من هيكلية قسم"),
        new("identity.roles", AuditAction.Insert, null, "role.created", "role", "أنشأ دورًا"),
        new("identity.roles", AuditAction.Update, null, "role.updated", "role", "عدّل دورًا"),
        new("identity.roles", AuditAction.Delete, null, "role.deleted", "role", "حذف دورًا"),
        new("config.work_item_types", AuditAction.Insert, null, "type.created", "type", "أنشأ نوع عمل"),
        new("config.work_item_types", AuditAction.Update, null, "type.updated", "type", "عدّل نوع عمل"),
        new("config.statuses", AuditAction.Insert, null, "status.created", "status", "أنشأ حالة"),
        new("config.statuses", AuditAction.Update, null, "status.updated", "status", "عدّل حالة"),
        new("config.workflows", AuditAction.Insert, null, "workflow.created", "workflow", "أنشأ سير عمل"),
        new("config.workflows", AuditAction.Update, null, "workflow.updated", "workflow", "عدّل سير عمل"),
        new("config.system_settings", AuditAction.Update, null, "settings.updated", "settings", "عدّل إعدادات النظام"),
        new("config.relation_types", AuditAction.Insert, null, "relation-type.created", "relation-type", "أنشأ نوع رابط"),
        new("audit.exports", AuditAction.Insert, null, "audit.exported", "audit", "صدّر سجل التدقيق"),
        new("config.relation_types", AuditAction.Update, null, "relation-type.updated", "relation-type", "عدّل نوع رابط"),
    ];

    /// <summary>The security events are shown beside the audit log (R3) under these keys.</summary>
    internal static readonly IReadOnlyDictionary<SecurityEventType, (string Key, string Label)> Security = new Dictionary<SecurityEventType, (string, string)>
    {
        [SecurityEventType.LoginSucceeded] = ("auth.login", "سجّل الدخول"),
        [SecurityEventType.LoginFailed] = ("auth.login_failed", "محاولة دخول مرفوضة"),
        [SecurityEventType.LockedOut] = ("auth.locked_out", "قُفل الحساب بعد محاولات فاشلة"),
        [SecurityEventType.PermissionDenied] = ("auth.permission_denied", "محاولة بدون صلاحية"),
        [SecurityEventType.PasswordChanged] = ("auth.password_changed", "غيّر كلمة المرور"),
        [SecurityEventType.PasswordReset] = ("auth.password_reset", "أعاد تعيين كلمة المرور"),
        [SecurityEventType.SessionsRevoked] = ("auth.sessions_revoked", "أنهى الجلسات"),
    };

    private static readonly string[] Stamps = ["createdAt", "createdBy", "updatedAt", "updatedBy"];

    /// <summary>The rule of a stored row: the first one of its table and action whose column is among the changed ones.</summary>
    public static (string Key, string SubjectType, string Label) Describe(string entity, AuditAction action, string? after)
    {
        HashSet<string>? columns = null;
        foreach (var rule in Rules.Where(r => r.Table == entity && r.Action == action))
        {
            columns ??= Columns(after);
            if (rule.Column is null || columns.Contains(rule.Column))
            {
                return (rule.Key, rule.SubjectType, rule.Label);
            }
        }

        var table = entity[(entity.IndexOf('.', StringComparison.Ordinal) + 1)..];
        var verb = action switch { AuditAction.Insert => "created", AuditAction.Delete => "deleted", _ => "updated" };
        return ($"{table}.{verb}", table, verb switch { "created" => "أنشأ سجلًا", "deleted" => "حذف سجلًا", _ => "عدّل سجلًا" });
    }

    /// <summary>R1: the changed columns of an update (stamps left out); an insert or delete lists none, the action says it all.</summary>
    public static IReadOnlyList<AuditFieldChange> Changes(AuditAction action, string? before, string? after)
    {
        if (action != AuditAction.Update || after is null)
        {
            return [];
        }

        using var now = JsonDocument.Parse(after);
        using var was = JsonDocument.Parse(before ?? "{}");
        return [.. now.RootElement.EnumerateObject()
            .Where(p => !Stamps.Contains(p.Name))
            .Select(p => new AuditFieldChange(p.Name, was.RootElement.TryGetProperty(p.Name, out var old) ? Show(old) : null, Show(p.Value)))];
    }

    private static string? Show(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null ? null : value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();

    private static HashSet<string> Columns(string? after)
    {
        if (after is null)
        {
            return [];
        }

        using var document = JsonDocument.Parse(after);
        return [.. document.RootElement.EnumerateObject().Select(p => p.Name)];
    }
}
