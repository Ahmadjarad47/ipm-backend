using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Documents.Commands.CreateDocument;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Documents.CreateDocument;

internal sealed class CreateDocumentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("projects/{id:guid}/documents", async (Guid id, DocumentRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new CreateDocumentCommand(id, r.Title, r.TypeId, r.Body), ct))
                    .ToCreatedETagResult(response, d => d.Version, d => $"/api/v1/documents/{d.Id}"))
            .WithTags(ProjectsTags.Documents)
            .WithSummary("إنشاء مستند")
            .WithDescription("بصلاحية documents.manage والمشروع غير مؤرشف. العنوان مطلوب حتى 200، والنص حتى 50000، والنوع مفعّل أو فاضي (بياخد الافتراضي). 400 Document.Invalid.");
}
