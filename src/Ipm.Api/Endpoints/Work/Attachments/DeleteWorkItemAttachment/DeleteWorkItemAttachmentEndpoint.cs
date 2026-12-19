using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.WorkItemAttachments.Commands.DeleteWorkItemAttachment;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Attachments.DeleteWorkItemAttachment;

internal sealed class DeleteWorkItemAttachmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("work-items/{workItemId:guid}/attachments/{id:guid}", async (Guid workItemId, Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteWorkItemAttachmentCommand(workItemId, id), ct)).ToHttpResult())
            .WithTags(WorkTags.Attachments)
            .WithSummary("حذف مرفق عمل")
            .WithDescription("بصلاحية files.delete، أو رافع الملف نفسه ومعه files.upload. حذف ناعم: الملف بيضل بالتخزين وبالتدقيق.");
}
