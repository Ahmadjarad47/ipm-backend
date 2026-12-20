using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Favorites.Commands.AddProjectFavorite;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Favorites.AddProjectFavorite;

internal sealed class AddProjectFavoriteEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("projects/{id:guid}/favorite", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new AddProjectFavoriteCommand(id), ct)).ToHttpResult())
            .WithTags(ProjectsTags.Favorites)
            .WithSummary("إضافة المشروع للمفضّلة")
            .WithDescription("لأي مستخدم بيشوف المشروع (وإلا 404). الإضافة مرتين نجاح (204).");
}
