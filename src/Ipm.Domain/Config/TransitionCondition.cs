namespace Ipm.Domain.Config;

/// <summary>Spec 15 R12 (OpenProject's workflow rows for the author and the assignee).</summary>
public enum TransitionCondition
{
    Always = 0,
    Author = 1,
    Assignee = 2,
}
