namespace Ipm.Domain.Config;

/// <summary>Spec 15 R12: who may take a transition: holders of <paramref name="RoleId"/> in the project, always or only as author or assignee.</summary>
public sealed record TransitionRule(Guid RoleId, TransitionCondition When);
