using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>Rule numbers refer to docs/modules/14-openproject-parity.md §4.</summary>
public static class WorkItemAttachmentErrors
{
    /// <summary>R7.</summary>
    public static readonly Error TooMany = Error.Validation(
        "Attachment.TooMany", $"أرفق من ملف واحد إلى {WorkItemAttachment.MaxPerRequest} ملفات في الطلب الواحد.");

    /// <summary>R7.</summary>
    public static Error Empty(string fileName) => Error.Validation("Attachment.Empty", $"الملف «{fileName}» فارغ.");

    /// <summary>R7.</summary>
    public static Error TooLarge(string fileName, int maxMb) =>
        Error.Validation("Attachment.TooLarge", $"الملف «{fileName}» يتجاوز الحد المسموح ({maxMb} م.ب).");

    /// <summary>R7.</summary>
    public static Error TypeNotAllowed(string fileName) => Error.Validation("Attachment.TypeNotAllowed", $"نوع الملف «{fileName}» غير مسموح.");

    /// <summary>R8, R9: a hidden project, a deleted file and a wrong id are the same answer.</summary>
    public static readonly Error NotFound = Error.NotFound("Attachment.NotFound", "المرفق غير موجود أو لا تملك صلاحية الاطلاع عليه.");
}
