namespace Ipm.Domain.Identity;

/// <summary>
/// The 57 permission keys of the system, identical to the front end's <c>PERMISSION_GROUPS</c> (SRS §2.3).
/// They are code, not data: every endpoint names the one it needs; who holds them is configured through roles.
/// Adding a key here gives it to the built-in <c>system_admin</c> role at the next start (the seeder syncs it).
/// </summary>
public static class Permissions
{
    public const string ProjectsView = "projects.view";
    public const string ProjectsCreate = "projects.create";
    public const string ProjectsEdit = "projects.edit";
    public const string ProjectsArchive = "projects.archive";
    public const string ProjectsMembersManage = "projects.members.manage";

    public const string TasksView = "tasks.view";
    public const string TasksCreate = "tasks.create";
    public const string TasksEdit = "tasks.edit";
    public const string TasksAssign = "tasks.assign";
    public const string TasksDelete = "tasks.delete";

    public const string StatusesManage = "statuses.manage";
    public const string WorkflowsManage = "workflows.manage";
    public const string WorkflowTransition = "workflow.transition";

    public const string ApprovalsRequest = "approvals.request";
    public const string ApprovalsView = "approvals.view";
    public const string ApprovalsDecide = "approvals.decide";
    public const string ApprovalsConfigure = "approvals.configure";

    public const string CommentsCreate = "comments.create";
    public const string CommentsEditOwn = "comments.edit_own";
    public const string FilesUpload = "files.upload";
    public const string FilesDownload = "files.download";
    public const string FilesDelete = "files.delete";

    public const string GitView = "git.view";
    public const string GitManage = "git.manage";
    public const string GitSync = "git.sync";

    public const string RolesManage = "roles.manage";
    public const string PermissionsAssign = "permissions.assign";
    public const string AuditView = "audit.view";
    public const string AuditExport = "audit.export";
    public const string AuditOverride = "audit.override";
    public const string SettingsManage = "settings.manage";

    public const string DashboardView = "dashboard.view";
    public const string ReportsView = "reports.view";
    public const string ReportsExport = "reports.export";

    public const string WorkItemTypesView = "workitem.types.view";
    public const string WorkItemTypesManage = "workitem.types.manage";
    public const string WorkItemFieldsManage = "workitem.fields.manage";
    public const string ProjectWorkItemTypesConfigure = "project.workitemtypes.configure";

    public const string WorkItemRelationsView = "workitem.relations.view";
    public const string WorkItemRelationsCreate = "workitem.relations.create";
    public const string WorkItemRelationsDelete = "workitem.relations.delete";
    public const string WorkItemRelationTypesManage = "workitem.relationtypes.manage";

    public const string DepartmentsView = "departments.view";
    public const string DepartmentsViewAll = "departments.view_all";
    public const string DepartmentsManage = "departments.manage";
    public const string DepartmentsTasksView = "departments.tasks.view";

    public const string StructureManage = "structure.manage";
    public const string StructureUpload = "structure.upload";

    /// <summary>Spec 14.8: create, change and delete the versions of a project.</summary>
    public const string VersionsManage = "versions.manage";

    /// <summary>Spec 15.1: log your own time, see and change your own entries.</summary>
    public const string TimeLog = "time.log";

    /// <summary>Spec 15.1: see everyone's time in the project.</summary>
    public const string TimeView = "time.view";

    /// <summary>Spec 15.1: log, change and delete other people's time.</summary>
    public const string TimeManage = "time.manage";

    /// <summary>Spec 16.1: see the meetings of the project (an invited person always sees their meeting).</summary>
    public const string MeetingsView = "meetings.view";

    /// <summary>Spec 16.1: create, change, close and delete meetings, their participants and agenda.</summary>
    public const string MeetingsManage = "meetings.manage";

    /// <summary>Spec 16.2: see the documents of the project and download their files.</summary>
    public const string DocumentsView = "documents.view";

    /// <summary>Spec 16.2: create, change and delete documents and their files.</summary>
    public const string DocumentsManage = "documents.manage";

    /// <summary>Spec 16.3: save a public view (for the project, or for everyone when held system-wide).</summary>
    public const string ViewsPublish = "views.publish";

    public static readonly IReadOnlyList<PermissionGroup> Groups =
    [
        Group("projects", "المشاريع",
            (ProjectsView, "عرض المشاريع التي أنت عضو فيها"),
            (ProjectsCreate, "إنشاء مشاريع جديدة"),
            (ProjectsEdit, "تعديل بيانات المشروع وإعداداته"),
            (ProjectsArchive, "أرشفة المشروع واستعادته"),
            (ProjectsMembersManage, "إضافة أعضاء المشروع وتغيير أدوارهم وإزالتهم"),
            (VersionsManage, "إدارة إصدارات المشروع: إنشاؤها وتعديلها وحذفها")),
        Group("time", "الوقت",
            (TimeLog, "تسجيل وقتك على الأعمال وتعديل سجلاتك"),
            (TimeView, "عرض وقت جميع أعضاء المشروع"),
            (TimeManage, "تسجيل وقت الآخرين وتعديله وحذفه")),
        Group("tasks", "المهام",
            (TasksView, "عرض الأعمال"),
            (TasksCreate, "إنشاء أعمال جديدة"),
            (TasksEdit, "تعديل بيانات الأعمال"),
            (TasksAssign, "تكليف الأعضاء بالأعمال"),
            (TasksDelete, "أرشفة الأعمال"),
            (ViewsPublish, "حفظ عروض عامة لأعضاء المشروع أو للجميع")),
        Group("meetings", "الاجتماعات والمستندات",
            (MeetingsView, "عرض اجتماعات المشروع"),
            (MeetingsManage, "إدارة الاجتماعات: إنشاؤها وتعديلها وإغلاقها وحذفها والمدعوون وجدول الأعمال"),
            (DocumentsView, "عرض مستندات المشروع وتنزيل مرفقاتها"),
            (DocumentsManage, "إدارة المستندات: إنشاؤها وتعديلها وحذفها ومرفقاتها")),
        Group("workflow", "سير العمل",
            (StatusesManage, "إدارة الحالات: إنشاؤها وتعديلها وتعطيلها"),
            (WorkflowsManage, "إدارة مسارات العمل والانتقالات المسموحة"),
            (WorkflowTransition, "نقل العمل بين الحالات")),
        Group("approvals", "الموافقات",
            (ApprovalsRequest, "إرسال طلبات موافقة"),
            (ApprovalsView, "عرض طلبات الموافقة ومسارها"),
            (ApprovalsDecide, "اتخاذ قرار الموافقة أو الرفض أو الإعادة"),
            (ApprovalsConfigure, "إعداد قوالب الموافقات ومراحلها")),
        Group("collaboration", "التعاون",
            (CommentsCreate, "إضافة تعليقات"),
            (CommentsEditOwn, "تعديل تعليقاتك خلال المهلة المحددة"),
            (FilesUpload, "رفع المرفقات"),
            (FilesDownload, "تنزيل المرفقات"),
            (FilesDelete, "حذف المرفقات")),
        Group("integration", "تكامل Git",
            (GitView, "عرض مستودعات Git وأحداثها"),
            (GitManage, "ربط المستودعات وإدارة الويب هوك"),
            (GitSync, "مزامنة أحداث Git وإعادة إرسالها")),
        Group("security", "الأمن والتدقيق",
            (RolesManage, "إدارة الأدوار: إنشاؤها وتعديلها وحذفها"),
            (PermissionsAssign, "إدارة المستخدمين وتعيين الأدوار لهم"),
            (AuditView, "عرض سجل التدقيق الكامل، بما فيه الأحداث الأمنية"),
            (AuditExport, "تصدير سجل التدقيق"),
            (AuditOverride, "تجاوز القيود المحمية، وكل استخدام له يُسجَّل"),
            (SettingsManage, "إدارة إعدادات النظام وقوالب المشاريع")),
        Group("reporting", "التقارير",
            (DashboardView, "عرض لوحة القيادة"),
            (ReportsView, "عرض التقارير والخط الزمني"),
            (ReportsExport, "تصدير التقارير")),
        Group("workItemTypes", "أنواع الأعمال",
            (WorkItemTypesView, "عرض أنواع الأعمال"),
            (WorkItemTypesManage, "إدارة أنواع الأعمال وقواعد التسلسل الهرمي"),
            (WorkItemFieldsManage, "إدارة الحقول الإضافية لأنواع الأعمال"),
            (ProjectWorkItemTypesConfigure, "تحديد الأنواع المسموحة والافتراضية داخل المشروع")),
        Group("relationships", "العلاقات",
            (WorkItemRelationsView, "عرض الروابط بين الأعمال"),
            (WorkItemRelationsCreate, "إنشاء روابط بين الأعمال"),
            (WorkItemRelationsDelete, "حذف الروابط بين الأعمال"),
            (WorkItemRelationTypesManage, "إدارة أنواع الروابط وأزواج الأنواع المسموحة")),
        Group("departments", "الأقسام",
            (DepartmentsView, "عرض قسمك وأرشيفه ولوحة قيادته"),
            (DepartmentsViewAll, "عرض كل الأقسام وأرشيفها ولوحات قيادتها"),
            (DepartmentsManage, "إنشاء الأقسام وتعديلها وتعطيلها"),
            (DepartmentsTasksView, "عرض أعمال القسم حتى خارج مشاريعك")),
        Group("structure", "الهيكلية",
            (StructureManage, "إدارة فولدرات الهيكلية: إضافتها وتسميتها وحذفها والاستيراد من zip، وحذف أي ملف"),
            (StructureUpload, "رفع الملفات لفولدرات قسمك وحذف ملفاتك")),
    ];

    /// <summary>Every key, in catalog order.</summary>
    public static readonly IReadOnlyList<string> All = [.. Groups.SelectMany(g => g.Permissions.Select(p => p.Key))];

    private static readonly HashSet<string> Known = [.. All];

    public static bool IsKnown(string permission) => Known.Contains(permission);

    private static PermissionGroup Group(string group, string label, params (string Key, string Label)[] permissions) =>
        new(group, label, [.. permissions.Select(p => new PermissionInfo(p.Key, p.Label))]);
}
