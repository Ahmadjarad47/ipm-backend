using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.ProjectFields.Commands.UpdateProjectFieldSection;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Config.ProjectFields.UpdateProjectFieldSection;

internal sealed class UpdateProjectFieldSectionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("project-field-sections/{id:guid}", async (Guid id, ProjectFieldSectionRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(new UpdateProjectFieldSectionCommand(id, r.Name, r.SortOrder ?? 0, r.Active ?? true, version), ct))
                    .ToETagResult(http.Response, s => s.Version);
            })
            .RequireAuthorization(Permissions.SettingsManage)
            .WithTags(ConfigTags.ProjectFields)
            .WithSummary("تعديل قسم لحقول المشاريع (If-Match)")
            .WithDescription("بصلاحية settings.manage.");
}
