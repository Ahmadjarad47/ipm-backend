using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.SavedViews.Queries.GetSavedViews;
using Mediator;

namespace Ipm.Api.Endpoints.Work.SavedViews.GetSavedViews;

internal sealed class GetSavedViewsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("views", async (ISender sender, CancellationToken ct, Guid? projectId = null) =>
                (await sender.Send(new GetSavedViewsQuery(projectId), ct)).ToHttpResult())
            .WithTags(WorkTags.Views)
            .WithSummary("العروض المحفوظة")
            .WithDescription(
                "لأي مستخدم مسجّل: كل عروضك الخاصة (مهما كان مشروعها) والعروض العامة للكل، ومع projectId كمان العروض العامة لهالمشروع "
                + "(والمشروع مرئي وإلا 404). canEdit لصاحب العرض، أو لمن معه views.publish إذا العرض عام.");
}
