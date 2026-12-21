using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Comments.Common;
using Ipm.Application.Features.Work.WorkItemAttachments.Common;

namespace Ipm.Application.Features.Work.WorkItemAttachments.Commands.UploadWorkItemAttachments;

/// <summary>Spec 14 R7: 1 to 10 files on a work item, all or nothing. <paramref name="Description"/> goes on every file of the request.</summary>
public sealed record UploadWorkItemAttachmentsCommand(Guid WorkItemId, IReadOnlyList<FileUpload> Files, string? Description)
    : ICommand<IReadOnlyList<WorkItemAttachmentResponse>>;
