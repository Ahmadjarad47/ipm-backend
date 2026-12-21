using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>
/// Spec 16.1: one item of a meeting's agenda: a title or a work item (or both), notes, a duration, who presents it, and the outcome
/// written during or after the meeting. Changed only through the <see cref="Meeting"/>.
/// </summary>
public sealed class MeetingAgendaItem : Entity
{
    public const int TitleMaxLength = 300;
    public const int TextMaxLength = 50000;

    private MeetingAgendaItem() { }

    internal MeetingAgendaItem(Guid meetingId, int position, AgendaItemSpec spec)
    {
        MeetingId = meetingId;
        Position = position;
        Apply(spec);
    }

    public Guid MeetingId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Notes { get; private set; } = string.Empty;

    public int? DurationMinutes { get; private set; }

    public Guid? PresenterId { get; private set; }

    public Guid? WorkItemId { get; private set; }

    /// <summary>1-based place in the agenda.</summary>
    public int Position { get; private set; }

    /// <summary>OpenProject's agenda backlog: kept with the meeting, not discussed in it.</summary>
    public bool InBacklog { get; private set; }

    public string Outcome { get; private set; } = string.Empty;

    /// <summary>R4: the shape of an item (the handler checked the work item and the presenter).</summary>
    public static Result Check(AgendaItemSpec spec)
    {
        var title = (spec.Title ?? string.Empty).Trim();
        if (title.Length > TitleMaxLength)
        {
            return MeetingErrors.Invalid($"عنوان البند حتى {TitleMaxLength} حرف.");
        }

        if ((spec.Notes ?? string.Empty).Length > TextMaxLength || (spec.Outcome ?? string.Empty).Length > TextMaxLength)
        {
            return MeetingErrors.Invalid($"الملاحظات والنتيجة حتى {TextMaxLength} حرف.");
        }

        if (spec.DurationMinutes is < 1 or > Meeting.MaxDurationMinutes)
        {
            return MeetingErrors.Invalid($"مدة البند من 1 إلى {Meeting.MaxDurationMinutes} دقيقة.");
        }

        return title.Length == 0 && spec.WorkItemId is null
            ? MeetingErrors.AgendaInvalid("البند لازم يكون إله عنوان أو عمل مربوط.")
            : Result.Success();
    }

    internal bool SameExceptOutcome(AgendaItemSpec spec) =>
        Title == (spec.Title ?? string.Empty).Trim() && Notes == (spec.Notes ?? string.Empty).Trim() && DurationMinutes == spec.DurationMinutes
        && PresenterId == spec.PresenterId && WorkItemId == spec.WorkItemId && InBacklog == spec.InBacklog;

    internal void Apply(AgendaItemSpec spec)
    {
        Title = (spec.Title ?? string.Empty).Trim();
        Notes = (spec.Notes ?? string.Empty).Trim();
        DurationMinutes = spec.DurationMinutes;
        PresenterId = spec.PresenterId;
        WorkItemId = spec.WorkItemId;
        InBacklog = spec.InBacklog;
        Outcome = (spec.Outcome ?? Outcome).Trim();
    }

    internal void SetOutcome(string? outcome) => Outcome = (outcome ?? Outcome).Trim();

    internal void MoveTo(int position) => Position = position;
}
