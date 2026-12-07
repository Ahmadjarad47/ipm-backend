using Ipm.Domain.Common;

namespace Ipm.Domain.Organization;

public static class DepartmentFileErrors
{
    /// <summary>R10, R11.</summary>
    public static readonly Error NotFound = Error.NotFound("DepartmentFile.NotFound", "الملف غير موجود.");

    /// <summary>R7.</summary>
    public static readonly Error TooMany = Error.Validation(
        "DepartmentFile.TooMany", $"يمكن رفع {DepartmentFile.MaxFilesPerUpload} ملفات كحد أقصى في المرة الواحدة.");

    /// <summary>R7: nothing was sent.</summary>
    public static readonly Error NoFiles = Error.Validation("DepartmentFile.NoFiles", "لم يتم إرسال أي ملف.");

    /// <summary>§5: the object store did not answer, or is not configured. Nothing was saved.</summary>
    public static readonly Error StorageUnavailable = Error.Unavailable(
        "FileStorage.Unavailable", "خدمة الملفات غير متاحة حالياً. حاول لاحقاً.");

    /// <summary>R7.</summary>
    public static Error Empty(string name) => Error.Validation("DepartmentFile.Empty", $"الملف «{name}» فارغ.");

    /// <summary>R7.</summary>
    public static Error TooLarge(string name, int maxMegabytes) =>
        Error.Validation("DepartmentFile.TooLarge", $"الملف «{name}» أكبر من الحد المسموح ({maxMegabytes} ميغابايت).");
}
