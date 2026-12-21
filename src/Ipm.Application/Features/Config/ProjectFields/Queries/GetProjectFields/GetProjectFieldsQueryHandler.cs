using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;
using Ipm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.ProjectFields.Queries.GetProjectFields;

internal sealed class GetProjectFieldsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetProjectFieldsQuery, ProjectFieldsResponse>
{
    public async ValueTask<Result<ProjectFieldsResponse>> Handle(GetProjectFieldsQuery query, CancellationToken cancellationToken)
    {
        var sections = await db.ProjectFieldSections.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Name).ToListAsync(cancellationToken);
        var fields = await db.ProjectFields.AsNoTracking().OrderBy(f => f.SortOrder).ThenBy(f => f.Label).ToListAsync(cancellationToken);
        return new ProjectFieldsResponse([.. sections.Select(s => s.ToResponse())], [.. fields.Select(f => f.ToResponse())]);
    }
}
