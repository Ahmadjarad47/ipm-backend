using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Documents.Commands.DeleteDocumentAttachment;

internal sealed class DeleteDocumentAttachmentCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : ICommandHandler<DeleteDocumentAttachmentCommand>
{
    public async ValueTask<Result> Handle(DeleteDocumentAttachmentCommand command, CancellationToken cancellationToken)
    {
        var loaded = await DocumentGuard.LoadAsync(db, currentUser, access, securityLog, command.DocumentId, Permissions.DocumentsManage, track: false, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error == DocumentErrors.NotFound ? DocumentErrors.AttachmentNotFound : loaded.Error;
        }

        var (_, guarded) = loaded.Value;
        var attachment = await db.DocumentAttachments.SingleOrDefaultAsync(a => a.Id == command.Id && a.DocumentId == command.DocumentId, cancellationToken);
        if (attachment is null || attachment.IsDeleted)
        {
            return DocumentErrors.AttachmentNotFound;
        }

        var editable = guarded.Project.EnsureEditable();
        if (editable.IsFailure)
        {
            return editable.Error;
        }

        attachment.Delete(guarded.Caller.UserId, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
