using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Versions.Commands.UpdateVersion;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Versions.UpdateVersion;

internal sealed class UpdateVersionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("versions/{id:guid}", async (Guid id, UpdateVersionRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new UpdateVersionCommand(id, r.Name, r.Description, r.StartDate, r.DueDate, r.Status, version), ct))
                    .ToETagResult(http.Response, v => v.Version);
            })
            .WithTags(ProjectsTags.Versions)
            .WithSummary("تعديل إصدار (If-Match)")
            .WithDescription("بصلاحية versions.manage. الإصدار المقفل أو المغلق ما بيقبل أعمالاً جديدة، والمربوط بيضل.");
}
