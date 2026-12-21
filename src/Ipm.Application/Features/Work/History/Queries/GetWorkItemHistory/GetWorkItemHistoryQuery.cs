using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.History.Common;

namespace Ipm.Application.Features.Work.History.Queries.GetWorkItemHistory;

public sealed record GetWorkItemHistoryQuery(Guid WorkItemId) : IQuery<IReadOnlyList<HistoryEntryResponse>>;
