using Ipm.Api.Infrastructure;
using Ipm.Application.Features.Config.TimeActivities.Commands.CreateTimeActivity;
using Ipm.Domain.Identity;
using Mediator;

namespace Ipm.Api.Endpoints.Config.TimeActivities.CreateTimeActivity;

internal sealed class CreateTimeActivityEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("time-activities", async (TimeActivityRequest r, ISender sender, HttpResponse response, CancellationToken ct) =>
                (await sender.Send(new CreateTimeActivityCommand(r.Name, r.SortOrder ?? 0, r.Active ?? true, r.IsDefault ?? false), ct))
                    .ToCreatedETagResult(response, a => a.Version, _ => "/api/v1/time-activities"))
            .RequireAuthorization(Permissions.SettingsManage)
            .WithTags(ConfigTags.TimeActivities)
            .WithSummary("إنشاء نوع نشاط")
            .WithDescription("بصلاحية settings.manage. الاسم فريد (409)، والافتراضي واحد.");
}
