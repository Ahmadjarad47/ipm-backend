using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Documents.Queries.GetProjectDocuments;

internal sealed class GetProjectDocumentsQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetProjectDocumentsQuery, IReadOnlyList<DocumentSummaryResponse>>
{
    public async ValueTask<Result<IReadOnlyList<DocumentSummaryResponse>>> Handle(GetProjectDocumentsQuery query, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ReadWithAsync(db, currentUser, access, securityLog, query.ProjectId, Permissions.DocumentsView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var documents = db.Documents.AsNoTracking().Where(d => d.ProjectId == query.ProjectId).OrderByDescending(d => d.CreatedAt).ThenBy(d => d.Id);
        return await DocumentReader.SummariesAsync(db, documents, cancellationToken);
    }
}
