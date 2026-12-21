using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Versions.Queries.GetProjectVersions;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Versions.GetProjectVersions;

internal sealed class GetProjectVersionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("projects/{id:guid}/versions", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetProjectVersionsQuery(id), ct)).ToHttpResult())
            .WithTags(ProjectsTags.Versions)
            .WithSummary("إصدارات المشروع مع تقدّمها")
            .WithDescription("لمن يشوف المشروع. لكل إصدار: عدد الأعمال المربوطة (غير المؤرشفة)، المنجز منها، والنسبة.");
}
