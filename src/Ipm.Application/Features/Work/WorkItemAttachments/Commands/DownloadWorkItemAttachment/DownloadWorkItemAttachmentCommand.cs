using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.CommentAttachments.Common;

namespace Ipm.Application.Features.Work.WorkItemAttachments.Commands.DownloadWorkItemAttachment;

/// <summary>Spec 14 R8. A command, not a query, because it writes to the audit log (like 05d).</summary>
public sealed record DownloadWorkItemAttachmentCommand(Guid WorkItemId, Guid Id, bool Inline) : ICommand<AttachmentDownload>;
