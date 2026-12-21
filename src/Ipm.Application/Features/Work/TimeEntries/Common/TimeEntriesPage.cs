namespace Ipm.Application.Features.Work.TimeEntries.Common;

/// <summary>Spec 15.1: a page of time entries and the total hours of everything the filter matches.</summary>
public sealed record TimeEntriesPage(IReadOnlyList<TimeEntryResponse> Items, int Page, int PageSize, int Total, decimal TotalHours);
