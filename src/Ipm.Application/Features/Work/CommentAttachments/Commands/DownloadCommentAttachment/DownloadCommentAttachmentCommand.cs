using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.CommentAttachments.Common;

namespace Ipm.Application.Features.Work.CommentAttachments.Commands.DownloadCommentAttachment;

/// <summary>Reads one file of a comment from the store (05d R9). It is a command because every download is written to the audit log (R10).</summary>
public sealed record DownloadCommentAttachmentCommand(Guid CommentId, Guid Id, bool Inline) : ICommand<AttachmentDownload>;
