using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.CommentAttachments.Commands.DownloadCommentAttachment;
using Mediator;
using Microsoft.Net.Http.Headers;

namespace Ipm.Api.Endpoints.Work.CommentAttachments.DownloadCommentAttachment;

/// <summary>05d R9, R10, R13: streams a file of a comment from the store. Only pictures may open in the page; everything else is a download.</summary>
internal sealed class DownloadCommentAttachmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("comments/{commentId:guid}/attachments/{id:guid}", async (Guid commentId, Guid id, ISender sender, HttpResponse response, CancellationToken ct, bool inline = false) =>
            {
                // Whatever the answer is, the browser must not guess another type for it.
                response.Headers.XContentTypeOptions = "nosniff";
                var result = await sender.Send(new DownloadCommentAttachmentCommand(commentId, id, inline), ct);
                if (result.IsFailure)
                {
                    return result.Error.ToProblem();
                }

                var file = result.Value;
                var disposition = new ContentDispositionHeaderValue(file.Inline ? "inline" : "attachment");
                disposition.SetHttpFileName(file.FileName);
                response.Headers.ContentDisposition = disposition.ToString();
                response.ContentLength = file.Size;
                return Results.Stream(file.Content, file.ContentType);
            })
            .WithTags(WorkTags.Comments)
            .WithSummary("تنزيل ملف من تعليق")
            .WithDescription(
                "لمن يشوف المشروع ومعه files.download. التعليق غير محذوف. المحتوى بيجي من خدمة التخزين. دائماً X-Content-Type-Options: nosniff. "
                + "الصور (png jpg jpeg gif فقط، وsvg أبداً) بنوعها، و?inline=true بيرجّعها inline للمعاينة. كل شي غيرها attachment بالاسم الأصلي والنوع application/octet-stream (ما عدا pdf بنوعه). "
                + "كل تنزيل بينسجّل بالتدقيق (commentAttachment.downloaded). 404 CommentAttachment.NotFound، و503 File.StorageUnavailable إذا خدمة التخزين واقفة.");
}
