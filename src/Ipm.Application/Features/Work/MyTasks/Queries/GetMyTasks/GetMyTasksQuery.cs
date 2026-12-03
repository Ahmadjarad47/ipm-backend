using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common.Pagination;

namespace Ipm.Application.Features.Work.MyTasks.Queries.GetMyTasks;

/// <summary>
/// The caller's own tasks across every project they can see (tasks.view). The caller is always the signed-in user, never a parameter.
/// <paramref name="State"/> is <c>open</c> (not done or cancelled, by due date) or <c>done</c> (done or cancelled, newest first).
/// <paramref name="Priorities"/> empty means no filter; <paramref name="Search"/> matches the ref or the title.
/// </summary>
public sealed record GetMyTasksQuery(
    string State,
    Guid? ProjectId,
    IReadOnlyList<string> Priorities,
    string? Search,
    PageRequest Page) : IQuery<MyTasksResponse>;
