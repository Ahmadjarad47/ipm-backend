using System.Security.Cryptography;
using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Abstractions.Settings;
using Ipm.Application.Abstractions.Storage;
using Ipm.Application.Features.Work.Comments.Common;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.Comments.Commands.CreateCommentWithFiles;

internal sealed class CreateCommentWithFilesCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog,
    IOrganizationSettings settings, IFileStorage storage, TimeProvider time)
    : ICommandHandler<CreateCommentWithFilesCommand, CommentResponse>
{
    public async ValueTask<Result<CommentResponse>> Handle(CreateCommentWithFilesCommand command, CancellationToken cancellationToken)
    {
        // R1: the same rules as a plain comment (05b R13) and the permission to upload.
        var guarded = await CommentSubjects.GuardAsync(
            db, currentUser, access, securityLog, command.SubjectType, command.SubjectId, Permissions.CommentsCreate, track: true, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (project, caller) = (guarded.Value.Project, guarded.Value.Caller);
        var allowed = await WorkItemGuard.RequireAsync(caller, project.Id, Permissions.FilesUpload, securityLog, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        if (project.IsArchived)
        {
            return CommentErrors.ProjectArchived;
        }

        // R7: everything is checked before anything is stored.
        var body = (command.Body ?? string.Empty).Trim();
        if (body.Length > Comment.BodyMaxLength)
        {
            return CommentErrors.Invalid($"نص التعليق حتى {Comment.BodyMaxLength} حرف.");
        }

        if (command.Files.Count == 0)
        {
            return CommentErrors.Invalid("أرفق ملفاً واحداً على الأقل، وللتعليق بدون ملفات استعمل POST /comments.");
        }

        if (command.Files.Count > CommentAttachment.MaxPerComment)
        {
            return CommentAttachmentErrors.TooMany;
        }

        var limits = await settings.GetAsync(cancellationToken);
        var maxBytes = limits.AttachmentMaxMb * 1024L * 1024L;
        var names = new List<string>(command.Files.Count);
        foreach (var file in command.Files)
        {
            var name = CommentAttachment.SanitizeFileName(file.FileName);
            if (file.Length <= 0)
            {
                return CommentAttachmentErrors.Empty(name);
            }

            if (file.Length > maxBytes)
            {
                return CommentAttachmentErrors.TooLarge(name, limits.AttachmentMaxMb);
            }

            if (!CommentAttachment.IsAllowed(CommentAttachment.ExtensionOf(name), limits.AttachmentExtensions))
            {
                return CommentAttachmentErrors.TypeNotAllowed(name);
            }

            names.Add(name);
        }

        var now = time.GetUtcNow();
        var mentions = await CommentSubjects.MentionsAsync(db, project, body, cancellationToken);
        var comment = Comment.Create(command.SubjectType, command.SubjectId, caller.UserId, body, mentions, now);

        // R7: the files go to the store first, then the comment and its rows are saved together. If anything fails, the stored files are removed.
        var stored = new List<string>();
        var saved = false;
        try
        {
            var attachments = new List<CommentAttachment>(command.Files.Count);
            for (var position = 0; position < command.Files.Count; position++)
            {
                var file = command.Files[position];
                var id = Guid.CreateVersion7();
                var key = CommentAttachment.StorageKeyFor(id, now);
                var attachment = CommentAttachment.Create(
                    id, comment.Id, project.Id, position, names[position], file.Length, await HashAsync(file, cancellationToken), key, caller.UserId);

                await using var content = file.OpenRead();
                var put = await storage.PutAsync(key, content, attachment.ContentType, cancellationToken);
                if (put.IsFailure)
                {
                    return put.Error;
                }

                stored.Add(key);
                attachments.Add(attachment);
            }

            db.Comments.Add(comment);
            db.CommentAttachments.AddRange(attachments);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            saved = true;
            return comment.ToResponse(attachments);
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

    /// <summary>The SHA-256 as lower case hex, read from the stream in chunks (the file is never held in memory).</summary>
    private static async Task<string> HashAsync(FileUpload file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenRead();
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(content, cancellationToken));
    }
}
