using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>Rule numbers refer to docs/modules/16-openproject-parity-3.md §4.</summary>
public static class SavedViewErrors
{
    /// <summary>R9: someone else's private view, a view of a hidden project and a wrong id are the same answer.</summary>
    public static readonly Error NotFound = Error.NotFound("SavedView.NotFound", "العرض غير موجود أو لا تملك صلاحية الاطلاع عليه.");

    /// <summary>R9.</summary>
    public static Error Invalid(string reason) => Error.Validation("SavedView.Invalid", reason);
}
