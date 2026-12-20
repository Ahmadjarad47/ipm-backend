using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.TimeActivities.Queries.GetTimeActivities;
using Mediator;

namespace Ipm.Api.Endpoints.Config.TimeActivities.GetTimeActivities;

internal sealed class GetTimeActivitiesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("time-activities", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetTimeActivitiesQuery(), ct)).ToHttpResult())
            .WithTags(ConfigTags.TimeActivities)
            .WithSummary("أنواع النشاط")
            .WithDescription("لأي مستخدم مسجّل، والمعطّلة معها active=false.");
}
