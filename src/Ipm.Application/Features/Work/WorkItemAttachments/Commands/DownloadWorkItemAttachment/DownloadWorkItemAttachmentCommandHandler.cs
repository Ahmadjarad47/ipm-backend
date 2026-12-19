using Ipm.Application.Abstractions.Auditing;
using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Abstractions.Storage;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Application.Features.Work.CommentAttachments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.WorkItemAttachments.Commands.DownloadWorkItemAttachment;

internal sealed class DownloadWorkItemAttachmentCommandHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, IFileStorage storage, IAuditFeed auditFeed)
    : ICommandHandler<DownloadWorkItemAttachmentCommand, AttachmentDownload>
{
    public async ValueTask<Result<AttachmentDownload>> Handle(DownloadWorkItemAttachmentCommand command, CancellationToken cancellationToken)
    {
        var attachment = await db.WorkItemAttachments.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == command.Id && a.WorkItemId == command.WorkItemId, cancellationToken);
        if (attachment is null || attachment.IsDeleted)
        {
            return WorkItemAttachmentErrors.NotFound; // R8, R9
        }

        var guarded = await ProjectGuard.ReadWithAsync(db, currentUser, access, securityLog, attachment.ProjectId, Permissions.FilesDownload, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error == ProjectErrors.NotFound ? WorkItemAttachmentErrors.NotFound : guarded.Error;
        }

        var opened = await storage.OpenReadAsync(attachment.StorageKey, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        try
        {
            await auditFeed.RecordWorkItemAttachmentDownloadAsync(
                currentUser.UserId, attachment.ProjectId, attachment.WorkItemId, attachment.Id, attachment.FileName, cancellationToken);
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
