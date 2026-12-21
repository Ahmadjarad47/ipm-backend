using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.CommentAttachments.Common;

namespace Ipm.Application.Features.Projects.Documents.Commands.DownloadDocumentAttachment;

/// <summary>Spec 16 R7 (documents.view). A command, not a query, because it writes to the audit log (like 05d and 14).</summary>
public sealed record DownloadDocumentAttachmentCommand(Guid DocumentId, Guid Id, bool Inline) : ICommand<AttachmentDownload>;
