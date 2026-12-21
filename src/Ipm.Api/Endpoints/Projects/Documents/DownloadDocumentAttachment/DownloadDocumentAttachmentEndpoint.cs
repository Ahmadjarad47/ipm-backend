using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Documents.Commands.DownloadDocumentAttachment;
using Mediator;
using Microsoft.Net.Http.Headers;

namespace Ipm.Api.Endpoints.Projects.Documents.DownloadDocumentAttachment;

/// <summary>
/// Spec 16 R7: streams a file of a document from the store, exactly like the files of a work item (spec 14 R8): pictures may open in the page,
/// videos come with their type and byte ranges (copied to a temporary file first, removed when the response ends).
/// </summary>
internal sealed class DownloadDocumentAttachmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("documents/{documentId:guid}/attachments/{id:guid}", async (
                    Guid documentId, Guid id, ISender sender, HttpResponse response, CancellationToken ct, bool inline = false) =>
            {
                response.Headers.XContentTypeOptions = "nosniff";
                var result = await sender.Send(new DownloadDocumentAttachmentCommand(documentId, id, inline), ct);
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
            .WithTags(ProjectsTags.Documents)
            .WithSummary("تنزيل مرفق مستند")
            .WithDescription(
                "بصلاحية documents.view. متل مرفقات العمل: دائماً nosniff، والصور (png jpg jpeg gif) مع ?inline=true للمعاينة، والفيديو بنوعه ومع Range، "
                + "و pdf بنوعه، والباقي application/octet-stream كمرفق. كل تنزيل بينسجّل بالتدقيق. 404 Attachment.NotFound، 503 إذا التخزين واقف.");
}
