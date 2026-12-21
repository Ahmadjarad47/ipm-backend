using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.TimeActivities.Common;
using Ipm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.TimeActivities.Queries.GetTimeActivities;

internal sealed class GetTimeActivitiesQueryHandler(IApplicationDbContext db) : IQueryHandler<GetTimeActivitiesQuery, IReadOnlyList<TimeActivityResponse>>
{
    public async ValueTask<Result<IReadOnlyList<TimeActivityResponse>>> Handle(GetTimeActivitiesQuery query, CancellationToken cancellationToken)
    {
        var rows = await db.TimeActivities.AsNoTracking().OrderBy(a => a.SortOrder).ThenBy(a => a.Name).ToListAsync(cancellationToken);
        return rows.Select(TimeActivityResponse.Of).ToList();
    }
}
