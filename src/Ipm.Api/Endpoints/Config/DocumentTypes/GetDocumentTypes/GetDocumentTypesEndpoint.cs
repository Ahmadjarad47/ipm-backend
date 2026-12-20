using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.DocumentTypes.Queries.GetDocumentTypes;
using Mediator;

namespace Ipm.Api.Endpoints.Config.DocumentTypes.GetDocumentTypes;

internal sealed class GetDocumentTypesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("document-types", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetDocumentTypesQuery(), ct)).ToHttpResult())
            .WithTags(ConfigTags.DocumentTypes)
            .WithSummary("أنواع المستندات")
            .WithDescription("لأي مستخدم مسجّل، والمعطّلة معها active=false.");
}
