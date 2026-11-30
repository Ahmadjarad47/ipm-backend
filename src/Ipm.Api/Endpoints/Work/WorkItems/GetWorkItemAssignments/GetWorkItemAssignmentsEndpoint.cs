using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.WorkItems.Queries.GetWorkItemAssignments;
using Mediator;

namespace Ipm.Api.Endpoints.Work.WorkItems.GetWorkItemAssignments;

internal sealed class GetWorkItemAssignmentsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("work-items/{id:guid}/assignments", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetWorkItemAssignmentsQuery(id), ct)).ToHttpResult())
            .WithTags(WorkTags.WorkItems)
            .WithSummary("سجل تكليف العمل (الأحدث أولاً)")
            .WithDescription("بصلاحية tasks.view بالمشروع. كل فترة: المكلَّف، قسمه وقت التكليف، متى ومين كلّفه، ومتى ومين أنهى التكليف.");
}
