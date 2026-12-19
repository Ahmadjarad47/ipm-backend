using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Watchers.Commands.UnwatchWorkItem;
using Ipm.Application.Features.Work.Watchers.Commands.WatchWorkItem;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Watchers.WatchWorkItem;

internal sealed class WatchWorkItemEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("work-items/{id:guid}/watch", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new WatchWorkItemCommand(id), ct)).ToHttpResult())
            .WithTags(WorkTags.Watchers)
            .WithSummary("تابِع العمل")
            .WithDescription("لنفسك، بصلاحية tasks.view. المتابعة مرتين نجاح. ما بتغيّر ETag العمل.");

        app.MapDelete("work-items/{id:guid}/watch", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UnwatchWorkItemCommand(id), ct)).ToHttpResult())
            .WithTags(WorkTags.Watchers)
            .WithSummary("إلغاء متابعة العمل")
            .WithDescription("لنفسك. إذا مو متابع نجاح كمان.");
    }
}
