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

namespace Ipm.Application.Features.Work.CommentAttachments.Commands.DownloadCommentAttachment;

internal sealed class DownloadCommentAttachmentCommandHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, IFileStorage storage, IAuditFeed auditFeed)
    : ICommandHandler<DownloadCommentAttachmentCommand, AttachmentDownload>
{
    public async ValueTask<Result<AttachmentDownload>> Handle(DownloadCommentAttachmentCommand command, CancellationToken cancellationToken)
    {
        var row = await (
                from a in db.CommentAttachments.AsNoTracking()
                join c in db.Comments.AsNoTracking() on a.CommentId equals c.Id
                where a.Id == command.Id && a.CommentId == command.CommentId
                select new { Attachment = a, c.IsDeleted, c.SubjectType, c.SubjectId })
            .SingleOrDefaultAsync(cancellationToken);

        // R9, R11: a wrong id, a deleted comment and a project the caller cannot see are the same 404.
        if (row is null || row.IsDeleted)
        {
            return CommentAttachmentErrors.NotFound;
        }

        var attachment = row.Attachment;
        var guarded = await ProjectGuard.ReadWithAsync(db, currentUser, access, securityLog, attachment.ProjectId, Permissions.FilesDownload, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error == ProjectErrors.NotFound ? CommentAttachmentErrors.NotFound : guarded.Error;
        }

        // R13: a store that is down fails the download the same way as the upload.
        var opened = await storage.OpenReadAsync(attachment.StorageKey, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        try
        {
            // R10: the download is an event of the audit log.
            var workItemId = row.SubjectType == CommentSubjectType.WorkItem ? row.SubjectId : (Guid?)null;
            await auditFeed.RecordCommentAttachmentDownloadAsync(
                currentUser.UserId, attachment.ProjectId, workItemId, attachment.CommentId, attachment.Id, attachment.FileName, cancellationToken);
        }
        catch
        {
            await opened.Value.DisposeAsync();
            throw;
        }

        var inline = command.Inline && attachment.IsInlineImage;
        return new AttachmentDownload(opened.Value, attachment.FileName, attachment.ServedContentType, attachment.SizeBytes, inline);
    }
}
