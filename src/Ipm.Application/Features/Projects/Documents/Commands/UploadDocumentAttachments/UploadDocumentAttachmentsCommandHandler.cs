using System.Security.Cryptography;
using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Abstractions.Settings;
using Ipm.Application.Abstractions.Storage;
using Ipm.Application.Features.Projects.Documents.Common;
using Ipm.Application.Features.Work.Comments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Projects.Documents.Commands.UploadDocumentAttachments;

internal sealed class UploadDocumentAttachmentsCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog,
    IOrganizationSettings settings, IFileStorage storage, TimeProvider time)
    : ICommandHandler<UploadDocumentAttachmentsCommand, IReadOnlyList<DocumentAttachmentResponse>>
{
    public async ValueTask<Result<IReadOnlyList<DocumentAttachmentResponse>>> Handle(UploadDocumentAttachmentsCommand command, CancellationToken cancellationToken)
    {
        // Access first (404, then 403), then the files (400): the limits are not shown to someone who may not upload.
        var loaded = await DocumentGuard.LoadAsync(db, currentUser, access, securityLog, command.DocumentId, Permissions.DocumentsManage, track: false, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var (document, guarded) = loaded.Value;
        var editable = guarded.Project.EnsureEditable();
        if (editable.IsFailure)
        {
            return editable.Error;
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

        // All or nothing: the files go to the store first, then the rows are saved together; on failure the stored files are removed.
        var now = time.GetUtcNow();
        var stored = new List<string>();
        var saved = false;
        try
        {
            var rows = new List<DocumentAttachment>(command.Files.Count);
            for (var i = 0; i < command.Files.Count; i++)
            {
                var file = command.Files[i];
                var id = Guid.CreateVersion7();
                var key = DocumentAttachment.StorageKeyFor(id, now);
                var row = DocumentAttachment.Create(id, document.Id, document.ProjectId, names[i], file.Length, await HashAsync(file, cancellationToken), key, guarded.Caller.UserId);

                await using var content = file.OpenRead();
                var put = await storage.PutAsync(key, content, row.ContentType, cancellationToken);
                if (put.IsFailure)
                {
                    return put.Error;
                }

                stored.Add(key);
                rows.Add(row);
            }

            db.DocumentAttachments.AddRange(rows);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            saved = true;
            return Result.Success<IReadOnlyList<DocumentAttachmentResponse>>(await DocumentReader.AttachmentsAsync(db, document.Id, [.. rows.Select(r => r.Id)], cancellationToken));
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
