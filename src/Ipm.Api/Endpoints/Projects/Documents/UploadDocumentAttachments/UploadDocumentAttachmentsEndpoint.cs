using Ipm.Api.Infrastructure;
using Ipm.Application.Abstractions.Settings;
using Ipm.Application.Features.Projects.Documents.Commands.UploadDocumentAttachments;
using Ipm.Application.Features.Work.Comments.Common;
using Ipm.Domain.Work;
using Mediator;
using Microsoft.AspNetCore.Http.Features;

namespace Ipm.Api.Endpoints.Projects.Documents.UploadDocumentAttachments;

/// <summary>Spec 16 R7: up to ten files on a document in one multipart request (form read here, limits from the settings, like spec 14).</summary>
internal sealed class UploadDocumentAttachmentsEndpoint : IEndpoint
{
    private const long FormOverhead = 1024 * 1024;

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("documents/{id:guid}/attachments", async (
                    Guid id, HttpRequest request, ISender sender, IOrganizationSettings settings, CancellationToken ct) =>
            {
                if (!request.HasFormContentType)
                {
                    return Results.Problem(
                        detail: "الطلب لازم يكون multipart/form-data.", statusCode: StatusCodes.Status415UnsupportedMediaType,
                        extensions: new Dictionary<string, object?> { ["code"] = "Request.NotMultipart" });
                }

                var limits = await settings.GetAsync(ct);
                var limit = (WorkItemAttachment.MaxPerRequest * limits.AttachmentMaxMb * 1024L * 1024L) + FormOverhead;
                var sizeLimit = request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
                if (sizeLimit is { IsReadOnly: false })
                {
                    sizeLimit.MaxRequestBodySize = limit;
                }

                IFormCollection form;
                try
                {
                    var feature = new FormFeature(request, new FormOptions { MultipartBodyLengthLimit = limit, BufferBodyLengthLimit = limit });
                    request.HttpContext.Features.Set<IFormFeature>(feature);
                    form = await feature.ReadFormAsync(ct);
                }
                catch (InvalidDataException)
                {
                    return Results.Problem(
                        detail: $"حجم الطلب يتجاوز الحد ({WorkItemAttachment.MaxPerRequest} ملفات بحجم {limits.AttachmentMaxMb} م.ب كحد أقصى للملف).",
                        statusCode: StatusCodes.Status413PayloadTooLarge, extensions: new Dictionary<string, object?> { ["code"] = "Request.TooLarge" });
                }

                var files = form.Files.GetFiles("files").Select(f => new FileUpload(f.FileName, f.Length, f.OpenReadStream)).ToList();
                var result = await sender.Send(new UploadDocumentAttachmentsCommand(id, files), ct);
                return result.ToCreatedResult(_ => $"/api/v1/documents/{id}");
            })
            .DisableAntiforgery()
            .Accepts<UploadDocumentAttachmentsRequest>("multipart/form-data")
            .WithTags(ProjectsTags.Documents)
            .WithSummary("رفع مرفقات على مستند")
            .WithDescription(
                "multipart/form-data: files (1 إلى 10، الحقل بيتكرر). بصلاحية documents.manage والمشروع غير مؤرشف. الحجم والنوع من الإعدادات "
                + "(attachmentMaxMb وattachmentExtensions). يا كل شي يا ولا شي. 503 File.StorageUnavailable إذا التخزين واقف.");
}
