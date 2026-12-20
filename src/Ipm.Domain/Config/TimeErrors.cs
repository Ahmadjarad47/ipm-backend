using Ipm.Domain.Common;

namespace Ipm.Domain.Config;

/// <summary>Rule numbers refer to docs/modules/15-openproject-parity-2.md §4.</summary>
public static class TimeErrors
{
    public static readonly Error ActivityNotFound = Error.NotFound("TimeActivity.NotFound", "نوع النشاط غير موجود.");

    /// <summary>R5.</summary>
    public static readonly Error ActivityInvalid = Error.Validation(
        "TimeActivity.Invalid", "اسم النشاط مطلوب حتى 60 حرفاً، والترتيب غير سالب، والافتراضي لازم يكون مفعّلاً.");

    /// <summary>R5.</summary>
    public static readonly Error ActivityNameTaken = Error.Conflict("TimeActivity.NameTaken", "يوجد نوع نشاط بنفس الاسم.");

    public static readonly Error EntryNotFound = Error.NotFound("TimeEntry.NotFound", "سجل الوقت غير موجود أو لا تملك صلاحية الاطلاع عليه.");

    /// <summary>R1.</summary>
    public static Error EntryInvalid(string reason) => Error.Validation("TimeEntry.Invalid", reason);
}
