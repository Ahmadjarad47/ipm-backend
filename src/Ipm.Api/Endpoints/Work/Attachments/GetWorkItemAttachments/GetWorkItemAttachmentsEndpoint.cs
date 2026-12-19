using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.WorkItemAttachments.Queries.GetWorkItemAttachments;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Attachments.GetWorkItemAttachments;

internal sealed class GetWorkItemAttachmentsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("work-items/{id:guid}/attachments", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetWorkItemAttachmentsQuery(id), ct)).ToHttpResult())
            .WithTags(WorkTags.Attachments)
            .WithSummary("مرفقات العمل")
            .WithDescription("بصلاحية tasks.view. الأقدم أولاً، بدون المحذوفة.");
}
