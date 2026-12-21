using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Work.SavedViews.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.SavedViews.Queries.GetSavedViews;

internal sealed class GetSavedViewsQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access)
    : IQueryHandler<GetSavedViewsQuery, IReadOnlyList<SavedViewResponse>>
{
    public async ValueTask<Result<IReadOnlyList<SavedViewResponse>>> Handle(GetSavedViewsQuery query, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(currentUser, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var me = caller.Value.UserId;
        var views = db.SavedViews.AsNoTracking();
        if (query.ProjectId is { } projectId)
        {
            if (!caller.Value.Can(Permissions.ProjectsView, projectId) || !await db.Projects.AnyAsync(p => p.Id == projectId, cancellationToken))
            {
                return ProjectErrors.NotFound;
            }

            views = views.Where(v => (v.OwnerId == me && !v.IsPublic) || (v.IsPublic && (v.ProjectId == null || v.ProjectId == projectId)));
        }
        else
        {
            views = views.Where(v => (v.OwnerId == me && !v.IsPublic) || (v.IsPublic && v.ProjectId == null));
        }

        var rows = await views.OrderBy(v => v.Name).ThenBy(v => v.Id).ToListAsync(cancellationToken);
        return await SavedViewRules.ToResponsesAsync(db, caller.Value, rows, cancellationToken);
    }
}
