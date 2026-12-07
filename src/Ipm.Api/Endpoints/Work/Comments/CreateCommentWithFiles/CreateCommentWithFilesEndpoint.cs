using Ipm.Api.Infrastructure;
using Ipm.Application.Abstractions.Settings;
using Ipm.Application.Features.Work.Comments.Commands.CreateCommentWithFiles;
using Ipm.Application.Features.Work.Comments.Common;
using Ipm.Domain.Work;
using Mediator;
using Microsoft.AspNetCore.Http.Features;

namespace Ipm.Api.Endpoints.Work.Comments.CreateCommentWithFiles;

/// <summary>
/// 05d R1 to R7: a comment with up to five files in one multipart request. The form is read here, not bound, because the limit of the request is
/// five files of the largest size the settings allow, and that is only known at request time.
/// </summary>
internal sealed class CreateCommentWithFilesEndpoint : IEndpoint
{
    private const long FormOverhead = 1024 * 1024;

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("comments/with-files", async (
                    HttpRequest request, ISender sender, IOrganizationSettings settings, HttpResponse response, CancellationToken ct) =>
            {
                if (!request.HasFormContentType)
                {
                    return Results.Problem(
                        detail: "الطلب لازم يكون multipart/form-data.", statusCode: StatusCodes.Status415UnsupportedMediaType,
                        extensions: new Dictionary<string, object?> { ["code"] = "Request.NotMultipart" });
                }

                var limits = await settings.GetAsync(ct);
                var limit = CommentAttachmentLimit(limits.AttachmentMaxMb);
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
                        detail: $"حجم الطلب يتجاوز الحد ({CommentAttachment.MaxPerComment} ملفات بحجم {limits.AttachmentMaxMb} م.ب كحد أقصى للملف).",
                        statusCode: StatusCodes.Status413PayloadTooLarge, extensions: new Dictionary<string, object?> { ["code"] = "Request.TooLarge" });
                }

                var type = KebabCaseEnum.ParseQuery<CommentSubjectType>(form["subjectType"].ToString(), "subjectType", out var typeProblem);
                if (type is null)
                {
                    return typeProblem ?? CommentErrors.Invalid("subjectType مطلوب: project أو work-item.").ToProblem();
                }

                if (!Guid.TryParse(form["subjectId"].ToString(), out var subjectId))
                {
                    return CommentErrors.Invalid("subjectId مطلوب (معرّف المشروع أو العمل).").ToProblem();
                }

                var files = form.Files.GetFiles("files").Select(f => new FileUpload(f.FileName, f.Length, f.OpenReadStream)).ToList();
                var result = await sender.Send(new CreateCommentWithFilesCommand(type.Value, subjectId, form["body"].ToString(), files), ct);
                return result.ToCreatedETagResult(response, c => c.Version, c => $"/api/v1/comments?subjectType={(c.SubjectType == CommentSubjectType.Project ? "project" : "work-item")}&subjectId={c.SubjectId}");
            })
            .DisableAntiforgery()
            .Accepts<CreateCommentWithFilesRequest>("multipart/form-data")
            .WithTags(WorkTags.Comments)
            .WithSummary("إضافة تعليق مع ملفات")
            .WithDescription(
                "multipart/form-data: subjectType (project أو work-item)، subjectId، body (اختياري إذا في ملف)، و files (1 إلى 5، الحقل بيتكرر). "
                + "بصلاحيتي comments.create و files.upload بالمشروع، والمشروع غير مؤرشف. الحجم والنوع من إعدادات النظام (attachmentMaxMb وattachmentExtensions)، "
                + "والملفات التنفيذية ممنوعة دائماً. يا كل شي يا ولا شي: لو فشل ملف ما بينحفظ لا تعليق ولا ملف. "
                + "400 TooMany/Empty/TooLarge/TypeNotAllowed، و503 File.StorageUnavailable إذا خدمة التخزين واقفة. حد حجم الطلب = 5 × attachmentMaxMb.");

    /// <summary>Five files of the largest size the settings allow, plus room for the text fields and the multipart framing.</summary>
    private static long CommentAttachmentLimit(int maxMb) => (CommentAttachment.MaxPerComment * maxMb * 1024L * 1024L) + FormOverhead;
}
