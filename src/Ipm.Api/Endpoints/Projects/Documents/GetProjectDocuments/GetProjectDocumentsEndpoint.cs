using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Documents.Queries.GetProjectDocuments;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Documents.GetProjectDocuments;

internal sealed class GetProjectDocumentsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("projects/{id:guid}/documents", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetProjectDocumentsQuery(id), ct)).ToHttpResult())
            .WithTags(ProjectsTags.Documents)
            .WithSummary("مستندات المشروع")
            .WithDescription("بصلاحية documents.view بالمشروع. الأحدث أولاً، بدون المحذوفة، ومع عدد المرفقات.");
}
