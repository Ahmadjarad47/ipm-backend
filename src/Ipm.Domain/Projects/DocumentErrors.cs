using Ipm.Domain.Common;

namespace Ipm.Domain.Projects;

/// <summary>Rule numbers refer to docs/modules/16-openproject-parity-3.md §4.</summary>
public static class DocumentErrors
{
    /// <summary>R6: a hidden project, a deleted document and a wrong id are the same answer.</summary>
    public static readonly Error NotFound = Error.NotFound("Document.NotFound", "المستند غير موجود أو لا تملك صلاحية الاطلاع عليه.");

    /// <summary>R6.</summary>
    public static readonly Error Invalid = Error.Validation(
        "Document.Invalid", $"عنوان المستند مطلوب حتى {Document.TitleMaxLength} حرف، والنص حتى {Document.BodyMaxLength} حرف.");

    /// <summary>R6.</summary>
    public static readonly Error TypeInvalid = Error.Validation("Document.Invalid", "نوع المستند غير موجود أو معطّل.");

    /// <summary>R7.</summary>
    public static readonly Error AttachmentNotFound = Error.NotFound("Attachment.NotFound", "المرفق غير موجود أو لا تملك صلاحية الاطلاع عليه.");
}
