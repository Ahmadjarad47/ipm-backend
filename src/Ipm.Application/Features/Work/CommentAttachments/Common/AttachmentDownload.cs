namespace Ipm.Application.Features.Work.CommentAttachments.Common;

/// <summary>The file to send (05d R9): the bytes (the caller disposes the stream), the original name, the type to serve it as, and whether it may open in the page.</summary>
public sealed record AttachmentDownload(Stream Content, string FileName, string ContentType, long Size, bool Inline);
