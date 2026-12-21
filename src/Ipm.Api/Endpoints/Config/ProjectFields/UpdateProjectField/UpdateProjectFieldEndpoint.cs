using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.ProjectFields.Commands.UpdateProjectField;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Config.ProjectFields.UpdateProjectField;

internal sealed class UpdateProjectFieldEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("project-fields/{id:guid}", async (Guid id, ProjectFieldRequest r, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(
                        new UpdateProjectFieldCommand(
                            id, r.Key, r.Type, r.Label, r.Multiple ?? false, r.Required ?? false, r.SectionId, r.SortOrder ?? 0, r.Options, r.Hint,
                            r.Min, r.Max, r.Active ?? true, version, r.GrantsRoleId), ct))
                    .ToETagResult(http.Response, f => f.Version);
            })
            .RequireAuthorization(Permissions.SettingsManage)
            .WithTags(ConfigTags.ProjectFields)
            .WithSummary("تعديل حقل مشروع (If-Match)")
            .WithDescription("بصلاحية settings.manage. ما بيتغيّر المفتاح ولا النوع (422)، وما بينشال خيار مستعمل بمشروع (422). الحقل ما بينحذف، بيتعطّل.");
}
