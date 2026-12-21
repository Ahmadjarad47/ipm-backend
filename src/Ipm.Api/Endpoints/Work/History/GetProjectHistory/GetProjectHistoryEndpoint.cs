using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.History.Queries.GetProjectHistory;
using Mediator;

namespace Ipm.Api.Endpoints.Work.History.GetProjectHistory;

internal sealed class GetProjectHistoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("projects/{id:guid}/openproject-history", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetProjectHistoryQuery(id), ct)).ToHttpResult())
            .WithTags(WorkTags.History)
            .WithSummary("سجل تغييرات المشروع من OpenProject")
            .WithDescription("للقراءة فقط، الأحدث أولاً.");
}
