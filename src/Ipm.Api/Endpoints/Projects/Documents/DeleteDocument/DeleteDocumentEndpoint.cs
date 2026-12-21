using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Documents.Commands.DeleteDocument;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Documents.DeleteDocument;

internal sealed class DeleteDocumentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("documents/{id:guid}", async (Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new DeleteDocumentCommand(id, version), ct)).ToHttpResult();
            })
            .WithTags(ProjectsTags.Documents)
            .WithSummary("حذف مستند (If-Match)")
            .WithDescription("بصلاحية documents.manage. حذف ناعم: المستند ومرفقاته بيضلوا بقاعدة البيانات والتخزين والتدقيق، وبيختفوا من القائمة.");
}
