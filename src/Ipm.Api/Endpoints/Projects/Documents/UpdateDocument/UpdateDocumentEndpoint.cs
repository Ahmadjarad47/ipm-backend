using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Documents.Commands.UpdateDocument;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Documents.UpdateDocument;

internal sealed class UpdateDocumentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("documents/{id:guid}", async (Guid id, DocumentRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new UpdateDocumentCommand(id, r.Title, r.TypeId, r.Body, version), ct)).ToETagResult(http.Response, d => d.Version);
            })
            .WithTags(ProjectsTags.Documents)
            .WithSummary("تعديل مستند (If-Match)")
            .WithDescription("بصلاحية documents.manage. نفس قواعد الإنشاء؛ النوع الحالي بيضل مسموح ولو تعطّل.");
}
