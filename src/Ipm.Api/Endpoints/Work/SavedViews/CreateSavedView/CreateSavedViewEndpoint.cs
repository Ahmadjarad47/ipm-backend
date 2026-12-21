using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.SavedViews.Commands.CreateSavedView;
using Mediator;

namespace Ipm.Api.Endpoints.Work.SavedViews.CreateSavedView;

internal sealed class CreateSavedViewEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("views", async (SavedViewRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new CreateSavedViewCommand(r.Name, r.ProjectId, r.IsPublic ?? false, r.State), ct))
                    .ToCreatedETagResult(response, v => v.Version, _ => "/api/v1/views"))
            .WithTags(WorkTags.Views)
            .WithSummary("حفظ عرض")
            .WithDescription(
                "الاسم مطلوب حتى 120، وstate حتى 16 ك.ب (400 SavedView.Invalid). الخاص لأي مستخدم؛ العام لمشروع بيحتاج views.publish بالمشروع، "
                + "والعام للكل بيحتاجها على مستوى النظام (403).");
}
