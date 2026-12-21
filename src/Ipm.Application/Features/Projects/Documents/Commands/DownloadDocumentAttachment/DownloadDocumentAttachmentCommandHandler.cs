using Ipm.Application.Abstractions.Auditing;
using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Abstractions.Storage;
using Ipm.Application.Features.Projects.Documents.Common;
using Ipm.Application.Features.Work.CommentAttachments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Documents.Commands.DownloadDocumentAttachment;

internal sealed class DownloadDocumentAttachmentCommandHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, IFileStorage storage, IAuditFeed auditFeed)
    : ICommandHandler<DownloadDocumentAttachmentCommand, AttachmentDownload>
{
    public async ValueTask<Result<AttachmentDownload>> Handle(DownloadDocumentAttachmentCommand command, CancellationToken cancellationToken)
    {
        var loaded = await DocumentGuard.LoadAsync(db, currentUser, access, securityLog, command.DocumentId, Permissions.DocumentsView, track: false, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error == DocumentErrors.NotFound ? DocumentErrors.AttachmentNotFound : loaded.Error;
        }

        var attachment = await db.DocumentAttachments.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == command.Id && a.DocumentId == command.DocumentId, cancellationToken);
        if (attachment is null || attachment.IsDeleted)
        {
            return DocumentErrors.AttachmentNotFound;
        }

        var opened = await storage.OpenReadAsync(attachment.StorageKey, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        try
        {
            await auditFeed.RecordDocumentAttachmentDownloadAsync(
                currentUser.UserId, attachment.ProjectId, attachment.DocumentId, attachment.Id, attachment.FileName, cancellationToken);
        }
        catch
        {
            await opened.Value.DisposeAsync();
            throw;
        }

        var inline = command.Inline && (attachment.IsInlineImage || attachment.IsVideo);
        return new AttachmentDownload(opened.Value, attachment.FileName, attachment.ServedContentType, attachment.SizeBytes, inline);
    }
}
