using Ipm.Application.Common.Pagination;

namespace Ipm.Application.Features.Work.MyTasks.Queries.GetMyTasks;

/// <summary>One page of the caller's tasks and the counts over all of them (the summary ignores paging, search and the filters).</summary>
public sealed record MyTasksResponse(PagedList<MyTaskItem> Page, MyTasksSummary Summary);
