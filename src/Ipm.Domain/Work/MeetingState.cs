namespace Ipm.Domain.Work;

/// <summary>Spec 16 R5: a closed meeting only takes outcomes and attendance until it is reopened.</summary>
public enum MeetingState
{
    Open,
    Closed,
}
