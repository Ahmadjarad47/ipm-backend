using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Work.SavedViews.Commands.UpdateSavedView;
using Mediator;

namespace Ipm.Api.Endpoints.Work.SavedViews.UpdateSavedView;

internal sealed class UpdateSavedViewEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("views/{id:guid}", async (Guid id, SavedViewRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new UpdateSavedViewCommand(id, r.Name, r.ProjectId, r.IsPublic ?? false, r.State, version), ct))
                    .ToETagResult(http.Response, v => v.Version);
            })
            .WithTags(WorkTags.Views)
            .WithSummary("تعديل عرض محفوظ (If-Match)")
            .WithDescription("لصاحبه، أو لمن معه views.publish إذا العرض عام (403). جعله عاماً أو نقله لمشروع تاني بيحتاج views.publish بالمكان الجديد.");
}
