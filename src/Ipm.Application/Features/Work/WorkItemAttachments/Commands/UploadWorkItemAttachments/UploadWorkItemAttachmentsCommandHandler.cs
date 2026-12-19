using System.Security.Cryptography;
using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Abstractions.Settings;
using Ipm.Application.Abstractions.Storage;
using Ipm.Application.Features.Work.Comments.Common;
using Ipm.Application.Features.Work.WorkItemAttachments.Common;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.WorkItemAttachments.Commands.UploadWorkItemAttachments;

internal sealed class UploadWorkItemAttachmentsCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog,
    IOrganizationSettings settings, IFileStorage storage, TimeProvider time)
    : ICommandHandler<UploadWorkItemAttachmentsCommand, IReadOnlyList<WorkItemAttachmentResponse>>
{
    public async ValueTask<Result<IReadOnlyList<WorkItemAttachmentResponse>>> Handle(UploadWorkItemAttachmentsCommand command, CancellationToken cancellationToken)
    {
        // Access first (404, then 403), then the files (400): the limits are not shown to someone who may not upload.
        var guarded = await WorkItemGuard.ReadAsync(db, currentUser, access, securityLog, command.WorkItemId, Permissions.FilesUpload, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (item, project, caller) = (guarded.Value.Item, guarded.Value.Project, guarded.Value.Caller);
        if (item.IsArchived)
        {
            return WorkItemErrors.Archived;
        }

        if (project.IsArchived)
        {
            return WorkItemErrors.ProjectArchived;
        }

        if (command.Files.Count is 0 or > WorkItemAttachment.MaxPerRequest)
        {
            return WorkItemAttachmentErrors.TooMany;
        }

        var limits = await settings.GetAsync(cancellationToken);
        var maxBytes = limits.AttachmentMaxMb * 1024L * 1024L;
        var names = new List<string>(command.Files.Count);
        foreach (var file in command.Files)
        {
            var name = CommentAttachment.SanitizeFileName(file.FileName);
            if (file.Length <= 0)
            {
                return WorkItemAttachmentErrors.Empty(name);
            }

            if (file.Length > maxBytes)
            {
                return WorkItemAttachmentErrors.TooLarge(name, limits.AttachmentMaxMb);
            }

            if (!CommentAttachment.IsAllowed(CommentAttachment.ExtensionOf(name), limits.AttachmentExtensions))
            {
                return WorkItemAttachmentErrors.TypeNotAllowed(name);
            }

            names.Add(name);
        }

        // All or nothing (like 05d R7): the files go to the store first, then the rows are saved together; on failure the stored files are removed.
        var now = time.GetUtcNow();
        var stored = new List<string>();
        var saved = false;
        try
        {
            var rows = new List<WorkItemAttachment>(command.Files.Count);
            for (var i = 0; i < command.Files.Count; i++)
            {
                var file = command.Files[i];
                var id = Guid.CreateVersion7();
                var key = WorkItemAttachment.StorageKeyFor(id, now);
                var row = WorkItemAttachment.Create(id, item.Id, project.Id, names[i], file.Length, await HashAsync(file, cancellationToken), key, command.Description, caller.UserId);

                await using var content = file.OpenRead();
                var put = await storage.PutAsync(key, content, row.ContentType, cancellationToken);
                if (put.IsFailure)
                {
                    return put.Error;
                }

                stored.Add(key);
                rows.Add(row);
            }

            db.WorkItemAttachments.AddRange(rows);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            saved = true;
            return Result.Success(await WorkItemAttachmentList.LoadAsync(db, item.Id, [.. rows.Select(r => r.Id)], cancellationToken));
        }
        finally
        {
            if (!saved)
            {
                foreach (var key in stored)
                {
                    await storage.DeleteAsync(key, CancellationToken.None);
                }
            }
        }
    }

    private static async Task<string> HashAsync(FileUpload file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenRead();
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(content, cancellationToken));
    }
}
