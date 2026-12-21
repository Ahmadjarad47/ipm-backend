using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.WorkItemAttachments.Commands.DownloadWorkItemAttachment;
using Mediator;
using Microsoft.Net.Http.Headers;

namespace Ipm.Api.Endpoints.Work.Attachments.DownloadWorkItemAttachment;

/// <summary>
/// Spec 14 R8: streams a file of a work item from the store. Pictures may open in the page; videos are served with their type and byte
/// ranges (the stream from the store cannot seek, so a video is first copied to a temporary file that is removed when the response ends).
/// </summary>
internal sealed class DownloadWorkItemAttachmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("work-items/{workItemId:guid}/attachments/{id:guid}", async (
                    Guid workItemId, Guid id, ISender sender, HttpResponse response, CancellationToken ct, bool inline = false) =>
            {
                response.Headers.XContentTypeOptions = "nosniff";
                var result = await sender.Send(new DownloadWorkItemAttachmentCommand(workItemId, id, inline), ct);
                if (result.IsFailure)
                {
                    return result.Error.ToProblem();
                }

                var file = result.Value;
                var disposition = new ContentDispositionHeaderValue(file.Inline ? "inline" : "attachment");
                disposition.SetHttpFileName(file.FileName);
                response.Headers.ContentDisposition = disposition.ToString();

                if (file.ContentType.StartsWith("video/", StringComparison.Ordinal))
                {
                    var temp = new FileStream(
                        Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
                    await using (file.Content)
                    {
                        await file.Content.CopyToAsync(temp, ct);
                    }

                    temp.Position = 0;
                    return Results.File(temp, file.ContentType, enableRangeProcessing: true);
                }

                response.ContentLength = file.Size;
                return Results.Stream(file.Content, file.ContentType);
            })
            .WithTags(WorkTags.Attachments)
            .WithSummary("تنزيل مرفق عمل")
            .WithDescription(
                "لمن يشوف المشروع ومعه files.download. دائماً nosniff. الصور (png jpg jpeg gif) و?inline=true للمعاينة؛ الفيديو (mp4 webm) بنوعه ومع Range للتشغيل؛ "
                + "pdf بنوعه؛ والباقي application/octet-stream كمرفق. كل تنزيل بينسجّل بالتدقيق. 404 Attachment.NotFound، 503 إذا التخزين واقف.");
}
