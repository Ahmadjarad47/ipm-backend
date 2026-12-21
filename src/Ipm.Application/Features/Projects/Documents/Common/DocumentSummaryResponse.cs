namespace Ipm.Application.Features.Projects.Documents.Common;

/// <summary>Spec 16.2: a document in the list of its project. <see cref="Version"/> is the ETag.</summary>
public sealed record DocumentSummaryResponse(
    Guid Id, Guid ProjectId, string Title, Guid? TypeId, string? TypeName, Guid AuthorId, string AuthorName, DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt, int AttachmentCount, uint Version);
