using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Documents.Commands.DeleteDocumentAttachment;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Documents.DeleteDocumentAttachment;

internal sealed class DeleteDocumentAttachmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("documents/{documentId:guid}/attachments/{id:guid}", async (Guid documentId, Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteDocumentAttachmentCommand(documentId, id), ct)).ToHttpResult())
            .WithTags(ProjectsTags.Documents)
            .WithSummary("حذف مرفق مستند")
            .WithDescription("بصلاحية documents.manage. حذف ناعم: الملف بيضل بالتخزين وبالتدقيق.");
}
