using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Projects.Commands.SetProjectParent;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Projects.SetProjectParent;

internal sealed class SetProjectParentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("projects/{id:guid}/parent", async (Guid id, SetProjectParentRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new SetProjectParentCommand(id, r.ParentId, version), ct)).ToETagResult(http.Response, p => p.Version);
            })
            .WithTags(ProjectsTags.Projects)
            .WithSummary("المشروع الأب (If-Match)")
            .WithDescription("بصلاحية projects.edit على المشروع وعلى الأب الجديد. null بيخليه مشروع رئيسي. ممنوع الأب المؤرشف أو أحد المشاريع الفرعية للمشروع نفسه (422).");
}
