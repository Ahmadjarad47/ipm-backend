using Ipm.Domain.Common;

namespace Ipm.Domain.Organization;

public static class DepartmentErrors
{
    public static readonly Error NotFound = Error.NotFound("Department.NotFound", "القسم غير موجود.");

    /// <summary>R2.</summary>
    public static readonly Error NameTaken = Error.Conflict("Department.NameTaken", "يوجد قسم بهذا الاسم.");

    /// <summary>R4.</summary>
    public static readonly Error Inactive = Error.Conflict("Department.Inactive", "القسم معطّل ولا يقبل موظفين أو تكليفات جديدة.");

    /// <summary>R3.</summary>
    public static readonly Error DefaultCannotBeDeactivated = Error.Conflict(
        "Department.DefaultCannotBeDeactivated", "لا يمكن تعطيل القسم الافتراضي.");

    /// <summary>R3.</summary>
    public static Error HasActiveMembers(int count) => Error.Conflict(
        "Department.HasActiveMembers", $"لا يمكن تعطيل قسم فيه {count} موظف نشط. انقل الموظفين أولًا.");
}
