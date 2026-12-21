using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Projects.Commands.SetProjectHealth;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Projects.SetProjectHealth;

internal sealed class SetProjectHealthEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("projects/{id:guid}/health", async (Guid id, SetProjectHealthRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new SetProjectHealthCommand(id, r.Health, r.Note, version), ct)).ToETagResult(http.Response, p => p.Version);
            })
            .WithTags(ProjectsTags.Projects)
            .WithSummary("حالة سير المشروع (If-Match)")
            .WithDescription("بصلاحية projects.edit. health: on-track at-risk off-track not-started finished discontinued أو null، و note حتى 4000 حرف. منفصلة عن حالة المشروع وما بتمر بسير عمل.");
}
