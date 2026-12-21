using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.DocumentTypes.Common;
using Ipm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.DocumentTypes.Queries.GetDocumentTypes;

internal sealed class GetDocumentTypesQueryHandler(IApplicationDbContext db) : IQueryHandler<GetDocumentTypesQuery, IReadOnlyList<DocumentTypeResponse>>
{
    public async ValueTask<Result<IReadOnlyList<DocumentTypeResponse>>> Handle(GetDocumentTypesQuery query, CancellationToken cancellationToken)
    {
        var rows = await db.DocumentTypes.AsNoTracking().OrderBy(t => t.SortOrder).ThenBy(t => t.Name).ToListAsync(cancellationToken);
        return rows.Select(DocumentTypeResponse.Of).ToList();
    }
}
