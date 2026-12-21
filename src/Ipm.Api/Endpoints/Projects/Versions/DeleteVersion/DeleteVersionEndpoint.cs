using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Versions.Commands.DeleteVersion;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Versions.DeleteVersion;

internal sealed class DeleteVersionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("versions/{id:guid}", async (Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new DeleteVersionCommand(id, version), ct)).ToHttpResult();
            })
            .WithTags(ProjectsTags.Versions)
            .WithSummary("حذف إصدار (If-Match)")
            .WithDescription("بصلاحية versions.manage، وبس إذا ما عليه ولا عمل (422 Version.InUse).");
}
