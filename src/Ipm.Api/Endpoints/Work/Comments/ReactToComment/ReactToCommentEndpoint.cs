using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.Comments.Commands.ReactToComment;
using Mediator;

namespace Ipm.Api.Endpoints.Work.Comments.ReactToComment;

/// <summary>Spec 15.3: add or remove your emoji on a comment.</summary>
internal sealed class ReactToCommentEndpoint : IEndpoint
{
    private const string Description = "بصلاحية comments.create على موضوع التعليق. الإيموجي: thumbs_up thumbs_down heart laugh hooray confused rocket eyes. التكرار نجاح.";

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("comments/{id:guid}/reactions/{emoji}", async (Guid id, string emoji, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ReactToCommentCommand(id, emoji, Add: true), ct)).ToHttpResult())
            .WithTags(WorkTags.Comments)
            .WithSummary("إضافة تفاعل على تعليق")
            .WithDescription(Description);

        app.MapDelete("comments/{id:guid}/reactions/{emoji}", async (Guid id, string emoji, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ReactToCommentCommand(id, emoji, Add: false), ct)).ToHttpResult())
            .WithTags(WorkTags.Comments)
            .WithSummary("حذف تفاعلك من تعليق")
            .WithDescription(Description);
    }
}
