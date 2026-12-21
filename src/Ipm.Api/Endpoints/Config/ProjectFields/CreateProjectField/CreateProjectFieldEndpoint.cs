using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.ProjectFields.Commands.CreateProjectField;
using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Config.ProjectFields.CreateProjectField;

internal sealed class CreateProjectFieldEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("project-fields", async (ProjectFieldRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(
                    new CreateProjectFieldCommand(
                        r.Key ?? string.Empty, r.Label, r.Type ?? FieldType.Text, r.Multiple ?? false, r.Required ?? false, r.SectionId, r.SortOrder ?? 0,
                        r.Options, r.Hint, r.Min, r.Max, r.Active ?? true, r.GrantsRoleId), ct))
                    .ToCreatedETagResult(response, f => f.Version, _ => "/api/v1/project-fields"))
            .RequireAuthorization(Permissions.SettingsManage)
            .WithTags(ConfigTags.ProjectFields)
            .WithSummary("إنشاء حقل مشروع")
            .WithDescription("بصلاحية settings.manage. المفتاح فريد وثابت (409)، والنوع ثابت. multiple للاختيار والمستخدم فقط.");
}
