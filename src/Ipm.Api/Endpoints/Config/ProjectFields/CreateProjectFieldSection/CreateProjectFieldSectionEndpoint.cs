using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.ProjectFields.Commands.CreateProjectFieldSection;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Config.ProjectFields.CreateProjectFieldSection;

internal sealed class CreateProjectFieldSectionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("project-field-sections", async (ProjectFieldSectionRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new CreateProjectFieldSectionCommand(r.Name, r.SortOrder ?? 0, r.Active ?? true), ct))
                    .ToCreatedETagResult(response, s => s.Version, _ => "/api/v1/project-fields"))
            .RequireAuthorization(Permissions.SettingsManage)
            .WithTags(ConfigTags.ProjectFields)
            .WithSummary("إنشاء قسم لحقول المشاريع")
            .WithDescription("بصلاحية settings.manage. الاسم فريد (409).");
}
