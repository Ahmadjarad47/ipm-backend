using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.History.Common;

namespace Ipm.Application.Features.Work.History.Queries.GetProjectHistory;

public sealed record GetProjectHistoryQuery(Guid ProjectId) : IQuery<IReadOnlyList<HistoryEntryResponse>>;
