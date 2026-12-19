using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Watchers.Common;

namespace Ipm.Application.Features.Work.Watchers.Queries.GetWatchers;

public sealed record GetWatchersQuery(Guid WorkItemId) : IQuery<IReadOnlyList<WatcherResponse>>;
