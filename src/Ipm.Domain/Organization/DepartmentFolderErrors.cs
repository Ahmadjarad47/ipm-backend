using Ipm.Domain.Common;

namespace Ipm.Domain.Organization;

public static class DepartmentFolderErrors
{
    /// <summary>R3.</summary>
    public static readonly Error NotFound = Error.NotFound("DepartmentFolder.NotFound", "الفولدر غير موجود.");

    /// <summary>R1.</summary>
    public static readonly Error InvalidName = Error.Validation(
        "DepartmentFolder.InvalidName", "اسم الفولدر غير صالح: من 1 إلى 120 حرفاً، بدون / أو \\.");

    /// <summary>R2.</summary>
    public static readonly Error NameTaken = Error.Conflict("DepartmentFolder.NameTaken", "يوجد فولدر بهذا الاسم في نفس المكان.");

    /// <summary>R3.</summary>
    public static readonly Error TooDeep = Error.Validation(
        "DepartmentFolder.TooDeep", $"لا يمكن تجاوز {DepartmentFolder.MaxDepth} مستويات من الفولدرات.");

    /// <summary>R12.</summary>
    public static Error ImportInvalid(string reason) => Error.Validation("DepartmentFolder.ImportInvalid", $"ملف الاستيراد غير صالح: {reason}.");
}
