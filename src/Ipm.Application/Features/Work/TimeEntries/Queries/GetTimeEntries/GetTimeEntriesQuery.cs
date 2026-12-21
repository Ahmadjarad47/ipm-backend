using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Common.Pagination;
using Ipm.Application.Features.Work.TimeEntries.Common;

namespace Ipm.Application.Features.Work.TimeEntries.Queries.GetTimeEntries;

/// <summary>Spec 15.1: the time the caller may see (R2), newest first, with the total hours of the whole filter.</summary>
public sealed record GetTimeEntriesQuery(Guid? ProjectId, Guid? UserId, Guid? WorkItemId, DateOnly? From, DateOnly? To, PageRequest Page) : IQuery<TimeEntriesPage>;
