using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Favorites.Commands.RemoveProjectFavorite;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Favorites.RemoveProjectFavorite;

internal sealed class RemoveProjectFavoriteEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("projects/{id:guid}/favorite", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RemoveProjectFavoriteCommand(id), ct)).ToHttpResult())
            .WithTags(ProjectsTags.Favorites)
            .WithSummary("إزالة المشروع من المفضّلة")
            .WithDescription("لأي مستخدم بيشوف المشروع (وإلا 404). الإزالة لمشروع مو بالمفضّلة نجاح (204).");
}
