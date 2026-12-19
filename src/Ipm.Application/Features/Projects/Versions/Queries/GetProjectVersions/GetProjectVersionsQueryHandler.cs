using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Application.Features.Projects.Versions.Common;
using Ipm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Versions.Queries.GetProjectVersions;

internal sealed class GetProjectVersionsQueryHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetProjectVersionsQuery, IReadOnlyList<VersionResponse>>
{
    public async ValueTask<Result<IReadOnlyList<VersionResponse>>> Handle(GetProjectVersionsQuery query, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ReadAsync(db, currentUser, access, securityLog, query.ProjectId, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var versions = await db.ProjectVersions.AsNoTracking()
            .Where(v => v.ProjectId == query.ProjectId)
            .OrderBy(v => v.DueDate == null)
            .ThenBy(v => v.DueDate)
            .ThenBy(v => v.Name)
            .ToListAsync(cancellationToken);
        var progress = await VersionProgress.LoadAsync(db, [.. versions.Select(v => v.Id)], cancellationToken);
        return versions.Select(v => v.ToResponse(progress)).ToList();
    }
}
