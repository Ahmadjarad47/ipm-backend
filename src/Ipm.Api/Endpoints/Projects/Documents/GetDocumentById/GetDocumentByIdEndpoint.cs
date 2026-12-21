using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Documents.Queries.GetDocumentById;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Documents.GetDocumentById;

internal sealed class GetDocumentByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("documents/{id:guid}", async (Guid id, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new GetDocumentByIdQuery(id), ct)).ToETagResult(response, d => d.Version))
            .WithTags(ProjectsTags.Documents)
            .WithSummary("مستند مع نصه ومرفقاته (ETag)")
            .WithDescription("بصلاحية documents.view. المحذوف والمخفي 404 Document.NotFound.");
}
