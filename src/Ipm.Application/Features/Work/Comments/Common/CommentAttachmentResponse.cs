namespace Ipm.Application.Features.Work.Comments.Common;

/// <summary>A file under a comment (05d R8). The bytes come from <c>GET /comments/{commentId}/attachments/{id}</c>.</summary>
public sealed record CommentAttachmentResponse(Guid Id, string FileName, string ContentType, long Size);
