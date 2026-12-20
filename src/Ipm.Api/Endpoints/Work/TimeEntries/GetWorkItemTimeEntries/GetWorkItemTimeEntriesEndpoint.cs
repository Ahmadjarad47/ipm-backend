using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.TimeEntries.Queries.GetWorkItemTimeEntries;
using Mediator;

namespace Ipm.Api.Endpoints.Work.TimeEntries.GetWorkItemTimeEntries;

internal sealed class GetWorkItemTimeEntriesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("work-items/{id:guid}/time-entries", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetWorkItemTimeEntriesQuery(id), ct)).ToHttpResult())
            .WithTags(WorkTags.Time)
            .WithSummary("وقت العمل")
            .WithDescription("سجلاتك دائماً، وسجلات الكل لمن معه time.view بالمشروع. الأحدث أولاً.");
}
