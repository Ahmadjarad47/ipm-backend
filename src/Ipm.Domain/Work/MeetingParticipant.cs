using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>Spec 16.1: someone invited to a meeting, or who attended it. Changed only through <see cref="Meeting.SetParticipants"/>.</summary>
public sealed class MeetingParticipant : Entity
{
    private MeetingParticipant() { }

    internal MeetingParticipant(Guid meetingId, ParticipantSpec spec)
    {
        MeetingId = meetingId;
        UserId = spec.UserId;
        Apply(spec);
    }

    public Guid MeetingId { get; private set; }

    public Guid UserId { get; private set; }

    public bool Invited { get; private set; }

    /// <summary>Null until attendance is taken.</summary>
    public bool? Attended { get; private set; }

    internal bool Same(ParticipantSpec spec) => Invited == spec.Invited && Attended == spec.Attended;

    internal void Apply(ParticipantSpec spec)
    {
        Invited = spec.Invited;
        Attended = spec.Attended;
    }
}
