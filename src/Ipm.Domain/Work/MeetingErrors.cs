using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>Rule numbers refer to docs/modules/16-openproject-parity-3.md §4.</summary>
public static class MeetingErrors
{
    /// <summary>R3: a hidden meeting and a wrong id are the same answer.</summary>
    public static readonly Error NotFound = Error.NotFound("Meeting.NotFound", "الاجتماع غير موجود أو لا تملك صلاحية الاطلاع عليه.");

    /// <summary>R1, R4: the shape of a meeting or an agenda item.</summary>
    public static Error Invalid(string reason) => Error.Validation("Meeting.Invalid", reason);

    /// <summary>R2.</summary>
    public static Error ParticipantsInvalid(string reason) => Error.Failure("Meeting.ParticipantsInvalid", reason);

    /// <summary>R4.</summary>
    public static Error AgendaInvalid(string reason) => Error.Failure("Meeting.AgendaInvalid", reason);

    /// <summary>R4.</summary>
    public static readonly Error AgendaItemNotFound = Error.NotFound("Meeting.AgendaItemNotFound", "بند جدول الأعمال غير موجود.");

    /// <summary>R5.</summary>
    public static readonly Error Closed = Error.Failure(
        "Meeting.Closed", "الاجتماع مغلق: ما بيتغيّر فيه إلا نتيجة البنود والحضور. أعد فتحه للتعديل.");
}
