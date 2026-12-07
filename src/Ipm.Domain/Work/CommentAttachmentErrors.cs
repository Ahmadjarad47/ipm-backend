using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>Rule numbers refer to docs/modules/05d-comment-attachments.md §4.</summary>
public static class CommentAttachmentErrors
{
    /// <summary>R3.</summary>
    public static readonly Error TooMany = Error.Validation("CommentAttachment.TooMany", $"الحد الأقصى {CommentAttachment.MaxPerComment} ملفات بالتعليق الواحد.");

    /// <summary>R4.</summary>
    public static Error Empty(string fileName) => Error.Validation("CommentAttachment.Empty", $"الملف «{fileName}» فارغ.");

    /// <summary>R4.</summary>
    public static Error TooLarge(string fileName, int maxMb) =>
        Error.Validation("CommentAttachment.TooLarge", $"الملف «{fileName}» يتجاوز الحد المسموح ({maxMb} م.ب).");

    /// <summary>R5.</summary>
    public static Error TypeNotAllowed(string fileName) =>
        Error.Validation("CommentAttachment.TypeNotAllowed", $"نوع الملف «{fileName}» غير مسموح.");

    /// <summary>R9, R11: a hidden project, a deleted comment and a wrong id are the same answer.</summary>
    public static readonly Error NotFound = Error.NotFound("CommentAttachment.NotFound", "المرفق غير موجود أو لا تملك صلاحية الاطلاع عليه.");
}
