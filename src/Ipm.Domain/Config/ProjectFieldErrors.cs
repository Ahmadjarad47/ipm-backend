using Ipm.Domain.Common;

namespace Ipm.Domain.Config;

public static class ProjectFieldErrors
{
    public static readonly Error NotFound = Error.NotFound("ProjectField.NotFound", "حقل المشروع غير موجود.");

    public static readonly Error SectionNotFound = Error.NotFound("ProjectField.SectionNotFound", "قسم حقول المشروع غير موجود.");

    /// <summary>R5.</summary>
    public static readonly Error KeyInvalid = Error.Validation(
        "ProjectField.KeyInvalid", "مفتاح الحقل: أحرف إنجليزية صغيرة وأرقام و_ ويبدأ بحرف (2 إلى 31 خانة).");

    /// <summary>R5.</summary>
    public static readonly Error KeyTaken = Error.Conflict("ProjectField.KeyTaken", "مفتاح الحقل مستخدم لحقل آخر.");

    /// <summary>R5.</summary>
    public static readonly Error KeyOrTypeImmutable = Error.Failure(
        "ProjectField.KeyOrTypeImmutable", "لا يمكن تغيير مفتاح الحقل أو نوعه بعد إنشائه.");

    /// <summary>R5.</summary>
    public static Error OptionInUse(IEnumerable<string> values) => Error.Failure(
        "ProjectField.OptionInUse", $"لا يمكن حذف خيارات مستخدمة في مشاريع: {string.Join("، ", values)}. غيّر اسمها أو عطّل الحقل.");

    public static Error Invalid(string reason) => Error.Validation("ProjectField.Invalid", reason);

    /// <summary>R11 (spec 16): a field that gives a role is a user field, and the role is a project role within the caller's permissions.</summary>
    public static Error GrantsRoleInvalid(string reason) => Error.Failure("ProjectField.Invalid", reason);

    public static readonly Error SectionInvalid = Error.Validation(
        "ProjectField.SectionInvalid", "اسم القسم مطلوب ولا يزيد على 100 حرف، والترتيب عدد غير سالب.");

    public static readonly Error SectionNameTaken = Error.Conflict("ProjectField.SectionNameTaken", "يوجد قسم بنفس الاسم.");
}
