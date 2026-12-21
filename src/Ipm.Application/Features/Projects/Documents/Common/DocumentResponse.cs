namespace Ipm.Application.Features.Projects.Documents.Common;

/// <summary>Spec 16.2: one document with its text and files. <see cref="Version"/> is the ETag.</summary>
public sealed record DocumentResponse(
    Guid Id, Guid ProjectId, string Title, Guid? TypeId, string? TypeName, Guid AuthorId, string AuthorName, DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt, int AttachmentCount, uint Version, string Body, IReadOnlyList<DocumentAttachmentResponse> Attachments);
