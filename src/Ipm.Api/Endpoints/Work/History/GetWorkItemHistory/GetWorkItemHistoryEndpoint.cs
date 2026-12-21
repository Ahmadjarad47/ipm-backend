using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.History.Queries.GetWorkItemHistory;
using Mediator;

namespace Ipm.Api.Endpoints.Work.History.GetWorkItemHistory;

internal sealed class GetWorkItemHistoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("work-items/{id:guid}/openproject-history", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetWorkItemHistoryQuery(id), ct)).ToHttpResult())
            .WithTags(WorkTags.History)
            .WithSummary("سجل تغييرات العمل من OpenProject")
            .WithDescription("للقراءة فقط، الأحدث أولاً. القيم نصوص محلولة وقت النقل. التغييرات الجديدة بـ IPM بسجل التدقيق.");
}
