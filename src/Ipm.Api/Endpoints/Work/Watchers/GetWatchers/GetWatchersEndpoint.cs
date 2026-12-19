using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Watchers.Queries.GetWatchers;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Watchers.GetWatchers;

internal sealed class GetWatchersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("work-items/{id:guid}/watchers", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetWatchersQuery(id), ct)).ToHttpResult())
            .WithTags(WorkTags.Watchers)
            .WithSummary("متابعو العمل")
            .WithDescription("بصلاحية tasks.view. الأقدم أولاً.");
}
