using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;

namespace Ipm.Application.Features.Projects.Documents.Queries.GetDocumentById;

internal sealed class GetDocumentByIdQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetDocumentByIdQuery, DocumentResponse>
{
    public async ValueTask<Result<DocumentResponse>> Handle(GetDocumentByIdQuery query, CancellationToken cancellationToken)
    {
        var loaded = await DocumentGuard.LoadAsync(db, currentUser, access, securityLog, query.Id, Permissions.DocumentsView, track: false, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        return await DocumentReader.DetailAsync(db, query.Id, cancellationToken);
    }
}
