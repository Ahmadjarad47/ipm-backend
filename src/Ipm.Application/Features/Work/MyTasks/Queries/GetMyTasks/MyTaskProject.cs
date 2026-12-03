namespace Ipm.Application.Features.Work.MyTasks.Queries.GetMyTasks;

/// <summary>A project that has tasks of the caller, with how many of them are open.</summary>
public sealed record MyTaskProject(Guid ProjectId, string Code, string Name, int Open);
