using Ipm.Domain.Common;

namespace Ipm.Domain.Config;

/// <summary>Rule numbers refer to docs/modules/16-openproject-parity-3.md §4.</summary>
public static class DocumentTypeErrors
{
    public static readonly Error NotFound = Error.NotFound("DocumentType.NotFound", "نوع المستند غير موجود.");

    /// <summary>R8.</summary>
    public static readonly Error Invalid = Error.Validation(
        "DocumentType.Invalid", $"اسم نوع المستند مطلوب حتى {DocumentType.NameMaxLength} حرفاً، والترتيب غير سالب.");

    /// <summary>R8.</summary>
    public static readonly Error DefaultInactive = Error.Failure("DocumentType.DefaultInactive", "نوع المستند الافتراضي لازم يكون مفعّلاً.");

    /// <summary>R8.</summary>
    public static readonly Error NameTaken = Error.Conflict("DocumentType.NameTaken", "يوجد نوع مستند بنفس الاسم.");
}
