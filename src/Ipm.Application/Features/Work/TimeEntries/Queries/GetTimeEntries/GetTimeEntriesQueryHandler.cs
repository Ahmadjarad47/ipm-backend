using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Work.TimeEntries.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.TimeEntries.Queries.GetTimeEntries;

internal sealed class GetTimeEntriesQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access)
    : IQueryHandler<GetTimeEntriesQuery, TimeEntriesPage>
{
    public async ValueTask<Result<TimeEntriesPage>> Handle(GetTimeEntriesQuery query, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(currentUser, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        // Only projects the caller can see at all.
        var entries = db.TimeEntries.AsNoTracking().VisibleTo(caller.Value);
        if (!caller.Value.Has(Permissions.ProjectsView))
        {
            var visible = caller.Value.ProjectPermissions.Where(p => p.Value.Contains(Permissions.ProjectsView)).Select(p => p.Key).ToList();
            entries = entries.Where(e => visible.Contains(e.ProjectId));
        }

        if (query.ProjectId is { } projectId) { entries = entries.Where(e => e.ProjectId == projectId); }
        if (query.UserId is { } userId) { entries = entries.Where(e => e.UserId == userId); }
        if (query.WorkItemId is { } itemId) { entries = entries.Where(e => e.WorkItemId == itemId); }
        if (query.From is { } from) { entries = entries.Where(e => e.SpentOn >= from); }
        if (query.To is { } to) { entries = entries.Where(e => e.SpentOn <= to); }

        var total = await entries.CountAsync(cancellationToken);
        var hours = await entries.SumAsync(e => (decimal?)e.Hours, cancellationToken) ?? 0;
        var page = entries.OrderByDescending(e => e.SpentOn).ThenByDescending(e => e.CreatedAt).ThenBy(e => e.Id).Skip(query.Page.Skip).Take(query.Page.Take);
        var items = await TimeEntryReader.ToResponsesAsync(db, page, cancellationToken);
        return new TimeEntriesPage(items, Math.Max(query.Page.Page, 1), query.Page.Take, total, hours);
    }
}
