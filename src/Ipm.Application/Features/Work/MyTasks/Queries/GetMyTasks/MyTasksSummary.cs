namespace Ipm.Application.Features.Work.MyTasks.Queries.GetMyTasks;

/// <summary>
/// Counts over every task of the caller: <paramref name="Open"/> (not done or cancelled), the open ones <paramref name="Overdue"/>, due
/// <paramref name="DueToday"/>, due later <paramref name="DueThisWeek"/> (after today up to the Friday ending the week), and <paramref name="Done"/>
/// (done or cancelled). <paramref name="ByProject"/> lists the projects the tasks are in, by code.
/// </summary>
public sealed record MyTasksSummary(int Open, int Overdue, int DueToday, int DueThisWeek, int Done, IReadOnlyList<MyTaskProject> ByProject);
