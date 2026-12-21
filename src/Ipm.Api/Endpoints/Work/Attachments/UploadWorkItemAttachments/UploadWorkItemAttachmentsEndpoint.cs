using Ipm.Api.Infrastructure;
using Ipm.Application.Abstractions.Settings;
using Ipm.Application.Features.Work.Comments.Common;
using Ipm.Application.Features.Work.WorkItemAttachments.Commands.UploadWorkItemAttachments;
using Ipm.Domain.Work;
using Mediator;
using Microsoft.AspNetCore.Http.Features;

namespace Ipm.Api.Endpoints.Work.Attachments.UploadWorkItemAttachments;

/// <summary>Spec 14 R7: up to ten files on a work item in one multipart request (form read here, limits from the settings, like 05d).</summary>
internal sealed class UploadWorkItemAttachmentsEndpoint : IEndpoint
{
    private const long FormOverhead = 1024 * 1024;

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("work-items/{id:guid}/attachments", async (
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
                var description = form["description"].ToString();
                var result = await sender.Send(new UploadWorkItemAttachmentsCommand(id, files, description), ct);
                return result.ToCreatedResult(_ => $"/api/v1/work-items/{id}/attachments");
            })
            .DisableAntiforgery()
            .Accepts<UploadWorkItemAttachmentsRequest>("multipart/form-data")
            .WithTags(WorkTags.Attachments)
            .WithSummary("رفع مرفقات على عمل")
            .WithDescription(
                "multipart/form-data: files (1 إلى 10، الحقل بيتكرر) و description اختياري. بصلاحية files.upload، والعمل ومشروعه غير مؤرشفين. "
                + "الحجم والنوع من الإعدادات (attachmentMaxMb وattachmentExtensions). يا كل شي يا ولا شي. 503 File.StorageUnavailable إذا التخزين واقف.");
}
