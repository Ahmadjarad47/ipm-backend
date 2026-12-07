namespace Ipm.Application.Features.Organization.DepartmentStructure.Common;

/// <summary>One file of a folder. <see cref="Size"/> is in bytes; <see cref="UploadedBy"/> is the user id and <see cref="UploadedByName"/> their name.</summary>
public sealed record DepartmentFileResponse(
    Guid Id,
    Guid FolderId,
    string FileName,
    long Size,
    string ContentType,
    Guid UploadedBy,
    string? UploadedByName,
    DateTimeOffset CreatedAt);
