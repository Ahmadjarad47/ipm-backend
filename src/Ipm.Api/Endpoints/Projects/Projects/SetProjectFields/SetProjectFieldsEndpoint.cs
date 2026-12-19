using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Projects.Projects.Commands.SetProjectFields;
using Mediator;

namespace Ipm.Api.Endpoints.Projects.Projects.SetProjectFields;

internal sealed class SetProjectFieldsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("projects/{id:guid}/fields", async (Guid id, SetProjectFieldsRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new SetProjectFieldsCommand(id, r.Fields, version), ct)).ToETagResult(http.Response, p => p.Version);
            })
            .WithTags(ProjectsTags.Projects)
            .WithSummary("قيم حقول المشروع (If-Match)")
            .WithDescription("بصلاحية projects.edit. القائمة كاملة { key: value }؛ الحقل المتعدد مصفوفة. القيم بتتحقق بتعريف الحقول (400 بمسار fields.<key>).");
}
