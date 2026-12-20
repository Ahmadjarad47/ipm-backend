using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.SavedViews.Commands.DeleteSavedView;
using Mediator;

namespace Ipm.Api.Endpoints.Work.SavedViews.DeleteSavedView;

internal sealed class DeleteSavedViewEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("views/{id:guid}", async (Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new DeleteSavedViewCommand(id, version), ct)).ToHttpResult();
            })
            .WithTags(WorkTags.Views)
            .WithSummary("حذف عرض محفوظ (If-Match)")
            .WithDescription("لصاحبه، أو لمن معه views.publish إذا العرض عام.");
}
