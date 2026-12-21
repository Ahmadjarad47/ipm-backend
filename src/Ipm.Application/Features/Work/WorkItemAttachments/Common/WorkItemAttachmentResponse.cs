namespace Ipm.Application.Features.Work.WorkItemAttachments.Common;

/// <summary>Spec 14.4: one file of a work item.</summary>
public sealed record WorkItemAttachmentResponse(
    Guid Id, string FileName, string ContentType, long Size, string Description, Guid UploadedBy, string UploadedByName, DateTimeOffset CreatedAt);
