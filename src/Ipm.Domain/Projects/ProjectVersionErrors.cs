using Ipm.Domain.Common;

namespace Ipm.Domain.Projects;

public static class ProjectVersionErrors
{
    /// <summary>Also the answer for a version of a project the caller cannot see.</summary>
    public static readonly Error NotFound = Error.NotFound("Version.NotFound", "الإصدار غير موجود أو لا تملك صلاحية الاطلاع عليه.");

    /// <summary>R16.</summary>
    public static readonly Error NameInvalid = Error.Validation("Version.NameInvalid", "اسم الإصدار مطلوب ولا يزيد على 60 حرفاً.");

    /// <summary>R16.</summary>
    public static readonly Error InvalidDates = Error.Validation("Version.InvalidDates", "تاريخ الاستحقاق يسبق تاريخ البداية.");

    /// <summary>R16.</summary>
    public static readonly Error StatusInvalid = Error.Validation("Version.StatusInvalid", "حالة الإصدار غير صالحة.");

    /// <summary>R16.</summary>
    public static readonly Error NameTaken = Error.Conflict("Version.NameTaken", "يوجد إصدار بنفس الاسم في هذا المشروع.");

    /// <summary>R16.</summary>
    public static Error InUse(int count) => Error.Failure(
        "Version.InUse", $"لا يمكن حذف الإصدار لأن {count} من الأعمال مرتبطة به. انقلها إلى إصدار آخر أولاً.");

    /// <summary>R16.</summary>
    public static readonly Error ProjectArchived = Error.Failure("Version.ProjectArchived", "المشروع مؤرشف ولا يمكن تعديل إصداراته.");
}
