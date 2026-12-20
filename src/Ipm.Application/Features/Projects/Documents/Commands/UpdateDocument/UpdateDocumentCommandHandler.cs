using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;

namespace Ipm.Application.Features.Projects.Documents.Commands.UpdateDocument;

internal sealed class UpdateDocumentCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<UpdateDocumentCommand, DocumentResponse>
{
    public async ValueTask<Result<DocumentResponse>> Handle(UpdateDocumentCommand command, CancellationToken cancellationToken)
    {
        var loaded = await DocumentGuard.LoadAsync(db, currentUser, access, securityLog, command.Id, Permissions.DocumentsManage, track: true, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var (document, guarded) = loaded.Value;
        if (!document.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var editable = guarded.Project.EnsureEditable();
        if (editable.IsFailure)
        {
            return editable.Error;
        }

        var type = await DocumentGuard.ChooseTypeAsync(db, command.TypeId, document.TypeId, cancellationToken); // R6
        if (type.IsFailure)
        {
            return type.Error;
        }

        var updated = document.Update(type.Value, command.Title, command.Body);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DocumentReader.DetailAsync(db, document.Id, cancellationToken);
    }
}
