namespace Ipm.Application.Features.Projects.Documents.Common;

/// <summary>Spec 16.2: one file of a document.</summary>
public sealed record DocumentAttachmentResponse(
    Guid Id, string FileName, string ContentType, long SizeBytes, Guid UploadedBy, string UploadedByName, DateTimeOffset CreatedAt);
