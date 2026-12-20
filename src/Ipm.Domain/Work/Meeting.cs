using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>
/// Spec 16.1: a meeting of a project (OpenProject's meetings): when, where and how long, who is invited and who attended, and an agenda.
/// Participants and agenda items are rows of their own, changed only here, and every change of them moves <see cref="Revision"/> and with
/// it the meeting's version (ETag). A closed meeting only takes outcomes and attendance until it is reopened (R5).
/// </summary>
public sealed class Meeting : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    string? IAuditSubject.AuditLabel => Title;

    public const int TitleMaxLength = 200;
    public const int LocationMaxLength = 200;
    public const int MaxDurationMinutes = 1440;

    private readonly List<MeetingParticipant> _participants = [];

    private readonly List<MeetingAgendaItem> _agenda = [];

    private Meeting() { }

    private Meeting(Guid id) : base(id) { }

    public Guid ProjectId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Location { get; private set; } = string.Empty;

    public DateTimeOffset StartsAt { get; private set; }

    public int DurationMinutes { get; private set; }

    public MeetingState State { get; private set; }

    public Guid AuthorId { get; private set; }

    /// <summary>OpenProject's meeting watchers (kept from the import; no endpoint changes them yet).</summary>
    public List<Guid> WatcherIds { get; private set; } = [];

    /// <summary>Counts participant and agenda changes, so the meeting version (ETag) moves even though they live in their own tables.</summary>
    public int Revision { get; private set; }

    public IReadOnlyCollection<MeetingParticipant> Participants => _participants;

    public IReadOnlyCollection<MeetingAgendaItem> Agenda => _agenda;

    public bool IsClosed => State == MeetingState.Closed;

    /// <summary>R1. <paramref name="id"/> is only given by the seed and the import.</summary>
    public static Result<Meeting> Create(
        Guid projectId, string title, string? location, DateTimeOffset startsAt, int durationMinutes, Guid authorId, Guid? id = null)
    {
        var meeting = id is { } fixedId ? new Meeting(fixedId) : new Meeting();
        meeting.ProjectId = projectId;
        meeting.AuthorId = authorId;
        meeting.State = MeetingState.Open;
        var updated = meeting.Apply(title, location, startsAt, durationMinutes);
        return updated.IsFailure ? updated.Error : meeting;
    }

    /// <summary>R1, R5.</summary>
    public Result Update(string title, string? location, DateTimeOffset startsAt, int durationMinutes) =>
        IsClosed ? MeetingErrors.Closed : Apply(title, location, startsAt, durationMinutes);

    /// <summary>
    /// R2, R5: replaces the whole participant list (users unique; membership of the project was checked by the handler). A closed meeting
    /// only takes attendance: the same people, invited as before. Those newly invited are told (<c>meeting.invited</c>).
    /// </summary>
    public Result SetParticipants(IReadOnlyCollection<ParticipantSpec> participants)
    {
        if (participants.Select(p => p.UserId).Distinct().Count() != participants.Count)
        {
            return MeetingErrors.ParticipantsInvalid("يوجد مستخدم مكرر في قائمة المدعوين.");
        }

        if (IsClosed && (participants.Count != _participants.Count
            || participants.Any(p => _participants.Find(x => x.UserId == p.UserId) is not { } existing || existing.Invited != p.Invited)))
        {
            return MeetingErrors.Closed;
        }

        var invitedBefore = _participants.Where(p => p.Invited).Select(p => p.UserId).ToHashSet();
        var changed = false;
        foreach (var gone in _participants.Where(p => participants.All(w => w.UserId != p.UserId)).ToList())
        {
            _participants.Remove(gone);
            changed = true;
        }

        foreach (var spec in participants)
        {
            var existing = _participants.Find(p => p.UserId == spec.UserId);
            if (existing is null)
            {
                _participants.Add(new MeetingParticipant(Id, spec));
                changed = true;
            }
            else if (!existing.Same(spec))
            {
                existing.Apply(spec);
                changed = true;
            }
        }

        if (changed)
        {
            Revision++;
        }

        var invited = participants.Where(p => p.Invited && !invitedBefore.Contains(p.UserId)).Select(p => p.UserId).ToList();
        if (invited.Count > 0)
        {
            RaiseDomainEvent(new Ipm.Domain.Activity.Events.MeetingInvited(Id, ProjectId, Title, StartsAt, invited));
        }

        return Result.Success();
    }

    /// <summary>R4, R5: a new item at the end of the agenda.</summary>
    public Result<MeetingAgendaItem> AddAgendaItem(AgendaItemSpec spec)
    {
        if (IsClosed)
        {
            return MeetingErrors.Closed;
        }

        var check = MeetingAgendaItem.Check(spec);
        if (check.IsFailure)
        {
            return check.Error;
        }

        var item = new MeetingAgendaItem(Id, _agenda.Count == 0 ? 1 : _agenda.Max(a => a.Position) + 1, spec);
        _agenda.Add(item);
        Revision++;
        return item;
    }

    /// <summary>R4, R5: a closed meeting only takes the outcome; anything else that differs is refused.</summary>
    public Result UpdateAgendaItem(Guid itemId, AgendaItemSpec spec)
    {
        var item = _agenda.Find(a => a.Id == itemId);
        if (item is null)
        {
            return MeetingErrors.AgendaItemNotFound;
        }

        var check = MeetingAgendaItem.Check(spec);
        if (check.IsFailure)
        {
            return check.Error;
        }

        if (IsClosed)
        {
            if (!item.SameExceptOutcome(spec))
            {
                return MeetingErrors.Closed;
            }

            item.SetOutcome(spec.Outcome);
        }
        else
        {
            item.Apply(spec);
        }

        Revision++;
        return Result.Success();
    }

    /// <summary>R4, R5. The places of the items after it close up.</summary>
    public Result RemoveAgendaItem(Guid itemId)
    {
        if (IsClosed)
        {
            return MeetingErrors.Closed;
        }

        var item = _agenda.Find(a => a.Id == itemId);
        if (item is null)
        {
            return MeetingErrors.AgendaItemNotFound;
        }

        _agenda.Remove(item);
        Renumber([.. _agenda.OrderBy(a => a.Position).Select(a => a.Id)]);
        Revision++;
        return Result.Success();
    }

    /// <summary>R4, R5: the new order is the full list of item ids, each once.</summary>
    public Result ReorderAgenda(IReadOnlyList<Guid> ids)
    {
        if (IsClosed)
        {
            return MeetingErrors.Closed;
        }

        if (ids.Count != _agenda.Count || ids.Distinct().Count() != ids.Count || ids.Any(id => _agenda.TrueForAll(a => a.Id != id)))
        {
            return MeetingErrors.AgendaInvalid("الترتيب لازم يحتوي كل بنود جدول الأعمال مرة وحدة.");
        }

        Renumber(ids);
        Revision++;
        return Result.Success();
    }

    /// <summary>R5. Closing a closed meeting changes nothing.</summary>
    public void Close()
    {
        if (!IsClosed)
        {
            State = MeetingState.Closed;
        }
    }

    /// <summary>R5.</summary>
    public void Reopen()
    {
        if (IsClosed)
        {
            State = MeetingState.Open;
        }
    }

    /// <summary>The import keeps OpenProject's meeting watchers.</summary>
    public void SetWatchers(IEnumerable<Guid> userIds) => WatcherIds = [.. userIds.Distinct()];

    private Result Apply(string title, string? location, DateTimeOffset startsAt, int durationMinutes)
    {
        var trimmed = (title ?? string.Empty).Trim();
        var place = (location ?? string.Empty).Trim();
        if (trimmed.Length is 0 or > TitleMaxLength)
        {
            return MeetingErrors.Invalid($"عنوان الاجتماع مطلوب حتى {TitleMaxLength} حرف.");
        }

        if (place.Length > LocationMaxLength)
        {
            return MeetingErrors.Invalid($"المكان حتى {LocationMaxLength} حرف.");
        }

        if (durationMinutes is < 1 or > MaxDurationMinutes)
        {
            return MeetingErrors.Invalid($"مدة الاجتماع من 1 إلى {MaxDurationMinutes} دقيقة.");
        }

        Title = trimmed;
        Location = place;
        StartsAt = startsAt;
        DurationMinutes = durationMinutes;
        return Result.Success();
    }

    private void Renumber(IReadOnlyList<Guid> ids)
    {
        for (var i = 0; i < ids.Count; i++)
        {
            _agenda.Find(a => a.Id == ids[i])!.MoveTo(i + 1);
        }
    }
}
