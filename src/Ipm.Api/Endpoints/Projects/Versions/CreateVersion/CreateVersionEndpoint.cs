using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Versions.Commands.CreateVersion;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Versions.CreateVersion;

internal sealed class CreateVersionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("projects/{id:guid}/versions", async (Guid id, CreateVersionRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new CreateVersionCommand(id, r.Name, r.Description, r.StartDate, r.DueDate, r.Status), ct))
                    .ToCreatedETagResult(response, v => v.Version, v => $"/api/v1/projects/{v.ProjectId}/versions"))
            .WithTags(ProjectsTags.Versions)
            .WithSummary("إنشاء إصدار")
            .WithDescription("بصلاحية versions.manage بالمشروع. الاسم فريد بالمشروع (409)، والحالة open أو locked أو closed (افتراضياً open).");
}
