using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.TimeEntries.Common;

namespace Ipm.Application.Features.Work.TimeEntries.Queries.GetWorkItemTimeEntries;

public sealed record GetWorkItemTimeEntriesQuery(Guid WorkItemId) : IQuery<IReadOnlyList<TimeEntryResponse>>;
